using System.Security.Cryptography;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Motor;
using Conciliador.Api.Seguranca;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conciliador.Api.Servicos;

public enum SituacaoImportacao
{
    Criada,
    ContaNaoEncontrada,
    Duplicada,
}

public sealed record ResultadoImportacao(SituacaoImportacao Situacao, Importacao? Importacao = null, Guid? ImportacaoExistente = null);

/// <summary>
/// Fluxo de uma importação (docs/03_arquitetura.md):
/// 1. confere a conta; 2. recusa extrato repetido (RF06); 3. manda os arquivos ao motor;
/// 4. grava movimentos, lançamentos, conciliações e alertas numa única transação.
/// Só a API grava no banco: o motor apenas calcula.
/// </summary>
public sealed partial class ServicoDeImportacao(
    ConciliadorDbContext banco,
    IClienteMotor motor,
    Auditor auditor,
    TimeProvider relogio,
    ILogger<ServicoDeImportacao> log)
{
    public async Task<ResultadoImportacao> ImportarAsync(
        Guid empresaId, Guid contaId, NovaImportacao pedido, CancellationToken cancelamento)
    {
        var contaExiste = await banco.ContasBancarias
            .AnyAsync(c => c.Id == contaId && c.EmpresaId == empresaId, cancelamento);
        if (!contaExiste)
        {
            return new(SituacaoImportacao.ContaNaoEncontrada);
        }

        var extrato = await LerAsync(pedido.Extrato!, cancelamento);
        var lancamentos = await LerAsync(pedido.Lancamentos!, cancelamento);
        var hashExtrato = Hash(extrato.Conteudo);

        var existente = await IdDaImportacaoRepetida(contaId, hashExtrato, cancelamento);
        if (existente is not null)
        {
            return new(SituacaoImportacao.Duplicada, ImportacaoExistente: existente);
        }

        var resposta = await motor.ConciliarAsync(
            extrato, lancamentos,
            new ParametrosConciliacao(pedido.DiasTolerancia, pedido.SimilaridadeMinima),
            cancelamento);

        var importacao = Montar(empresaId, contaId, pedido, extrato, lancamentos, hashExtrato, resposta);
        banco.Importacoes.Add(importacao);
        auditor.Registrar(
            AcoesDeAuditoria.ImportacaoCriada, empresaId, importacao.Id,
            Cortar($"{importacao.ArquivoExtrato} + {importacao.ArquivoLancamentos}", 500));
        try
        {
            await banco.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException erro) when (ViolouIndiceUnico(erro))
        {
            // Duas pessoas enviaram o mesmo extrato ao mesmo tempo: o índice único segurou.
            banco.ChangeTracker.Clear();
            var repetida = await IdDaImportacaoRepetida(contaId, hashExtrato, cancelamento);
            return new(SituacaoImportacao.Duplicada, ImportacaoExistente: repetida);
        }

        LogImportacaoGravada(
            log, importacao.Id, empresaId, importacao.TotalMovimentos, importacao.Exatos,
            importacao.Provaveis, importacao.TotalAlertas);
        return new(SituacaoImportacao.Criada, importacao);
    }

    /// <summary>
    /// Log gerado em tempo de compilação ([LoggerMessage]): não monta nada se o nível estiver desligado.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Information,
        Message = "Importação {ImportacaoId} da empresa {EmpresaId}: {Movimentos} movimentos, {Exatos} exatos, {Provaveis} prováveis, {Alertas} alertas")]
    private static partial void LogImportacaoGravada(
        ILogger log, Guid importacaoId, Guid empresaId, int movimentos, int exatos, int provaveis, int alertas);

    private static bool ViolouIndiceUnico(DbUpdateException erro) =>
        erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private Task<Guid?> IdDaImportacaoRepetida(Guid contaId, string hashExtrato, CancellationToken cancelamento) =>
        banco.Importacoes
            .Where(i => i.ContaBancariaId == contaId && i.HashExtrato == hashExtrato)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancelamento);

    private Importacao Montar(
        Guid empresaId,
        Guid contaId,
        NovaImportacao pedido,
        ArquivoEnviado extrato,
        ArquivoEnviado lancamentos,
        string hashExtrato,
        RespostaMotor resposta)
    {
        var agora = relogio.Agora();
        var importacao = new Importacao
        {
            EmpresaId = empresaId,
            ContaBancariaId = contaId,
            ArquivoExtrato = Cortar(extrato.Nome, 255),
            ArquivoLancamentos = Cortar(lancamentos.Nome, 255),
            HashExtrato = hashExtrato,
            HashLancamentos = Hash(lancamentos.Conteudo),
            DiasTolerancia = pedido.DiasTolerancia,
            SimilaridadeMinima = pedido.SimilaridadeMinima,
            TotalMovimentos = resposta.Resumo.MovimentosExtrato,
            TotalLancamentos = resposta.Resumo.Lancamentos,
            Exatos = resposta.Resumo.Exatos,
            Provaveis = resposta.Resumo.Provaveis,
            PendentesExtrato = resposta.Resumo.PendentesExtrato,
            PendentesLancamentos = resposta.Resumo.PendentesLancamentos,
            TotalAlertas = resposta.Resumo.Alertas,
            TaxaAutomatica = resposta.Resumo.TaxaAutomatica,
            CriadaEm = agora,
        };

        // O motor identifica as linhas pelo id do arquivo; o banco usa Guid.
        // Os dicionários traduzem um para o outro.
        var movimentos = resposta.Movimentos.ToDictionary(
            m => m.Id,
            m => new Movimento
            {
                EmpresaId = empresaId,
                ImportacaoId = importacao.Id,
                IdExterno = m.Id,
                Data = m.Data,
                Valor = m.Valor,
                Descricao = Cortar(m.Descricao, 500),
            });
        var lancs = resposta.Lancamentos.ToDictionary(
            l => l.Id,
            l => new Lancamento
            {
                EmpresaId = empresaId,
                ImportacaoId = importacao.Id,
                IdExterno = l.Id,
                Data = l.Data,
                Valor = l.Valor,
                Descricao = Cortar(l.Descricao, 500),
            });

        importacao.Movimentos.AddRange(movimentos.Values);
        importacao.Lancamentos.AddRange(lancs.Values);
        importacao.Conciliacoes.AddRange(resposta.Pares.Select(p =>
        {
            var exato = p.Nivel == "exato";
            return new Conciliacao
            {
                EmpresaId = empresaId,
                ImportacaoId = importacao.Id,
                MovimentoId = Buscar(movimentos, p.ExtratoId).Id,
                LancamentoId = Buscar(lancs, p.LancamentoId).Id,
                Nivel = exato ? NivelConciliacao.Exato : NivelConciliacao.Provavel,
                Situacao = exato ? SituacaoConciliacao.Conciliada : SituacaoConciliacao.Sugerida,
                Similaridade = p.Similaridade,
                CriadaEm = agora,
            };
        }));
        importacao.Alertas.AddRange(resposta.Alertas.Select(a => new Alerta
        {
            EmpresaId = empresaId,
            ImportacaoId = importacao.Id,
            Tipo = TipoDoAlerta(a.Tipo),
            Mensagem = Cortar(a.Mensagem, 300),
            MovimentoId = a.ExtratoId is null ? null : Buscar(movimentos, a.ExtratoId).Id,
            LancamentoId = a.LancamentoId is null ? null : Buscar(lancs, a.LancamentoId).Id,
            Data = a.Data,
            Valor = a.Valor,
            ValorLancamento = a.ValorLancamento,
            Descricao = Cortar(a.Descricao, 500),
        }));
        return importacao;
    }

    private static T Buscar<T>(Dictionary<string, T> linhas, string id) =>
        linhas.TryGetValue(id, out var linha)
            ? linha
            : throw new MotorIndisponivelException($"Resposta do motor cita a linha '{id}', que não veio na lista.");

    private static TipoAlerta TipoDoAlerta(string tipo) => tipo switch
    {
        "duplicidade" => TipoAlerta.Duplicidade,
        "sem_lancamento" => TipoAlerta.SemLancamento,
        "sem_movimento" => TipoAlerta.SemMovimento,
        "valor_divergente" => TipoAlerta.ValorDivergente,
        _ => throw new MotorIndisponivelException($"Tipo de alerta desconhecido: '{tipo}'."),
    };

    private static async Task<ArquivoEnviado> LerAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, cancelamento);
        return new ArquivoEnviado(Path.GetFileName(arquivo.FileName), memoria.ToArray());
    }

    /// <summary>SHA-256: a "impressão digital" do arquivo. Mesmo conteúdo = mesmo hash.</summary>
    private static string Hash(byte[] conteudo) => Convert.ToHexStringLower(SHA256.HashData(conteudo));

    private static string Cortar(string texto, int tamanho) => texto.Length <= tamanho ? texto : texto[..tamanho];
}
