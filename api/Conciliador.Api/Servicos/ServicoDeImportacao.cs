using System.Security.Cryptography;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Conciliador.Api.Seguranca;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conciliador.Api.Servicos;

public enum SituacaoImportacao
{
    Criada,
    Enfileirada,
    ContaNaoEncontrada,
    Duplicada,
}

public sealed record ResultadoImportacao(SituacaoImportacao Situacao, Importacao? Importacao = null, Guid? ImportacaoExistente = null);

/// <summary>
/// Fluxo de uma importação (docs/03_arquitetura.md):
/// 1. confere a conta; 2. recusa extrato repetido (RF06); 3. manda os arquivos ao motor;
/// 4. grava movimentos, lançamentos, conciliações e alertas numa única transação.
/// Arquivos grandes pulam o passo 3: vão para a fila, e o ProcessadorDaFila grava o resultado depois.
/// Só a API grava no banco: o motor apenas calcula.
/// </summary>
public sealed partial class ServicoDeImportacao(
    ConciliadorDbContext banco,
    IClienteMotor motor,
    IFilaDeConciliacao fila,
    ServicoDeCategorizacao categorizacao,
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

        var importacao = new Importacao
        {
            EmpresaId = empresaId,
            ContaBancariaId = contaId,
            ArquivoExtrato = MontadorDeImportacao.Cortar(extrato.Nome, 255),
            ArquivoLancamentos = MontadorDeImportacao.Cortar(lancamentos.Nome, 255),
            HashExtrato = hashExtrato,
            HashLancamentos = Hash(lancamentos.Conteudo),
            DiasTolerancia = pedido.DiasTolerancia,
            SimilaridadeMinima = pedido.SimilaridadeMinima,
            CriadaEm = relogio.Agora(),
        };
        var parametros = new ParametrosConciliacao(pedido.DiasTolerancia, pedido.SimilaridadeMinima);

        // Arquivo grande: não faz a pessoa esperar. O resultado chega pela fila (ADR 0023).
        if (fila.Aceita(extrato.Conteudo.LongLength + lancamentos.Conteudo.LongLength))
        {
            importacao.Estado = EstadoImportacao.NaFila;
        }
        else
        {
            var resposta = await motor.ConciliarAsync(extrato, lancamentos, parametros, cancelamento);
            banco.AddRange(MontadorDeImportacao.Preencher(importacao, resposta, importacao.CriadaEm));
        }

        banco.Importacoes.Add(importacao);
        auditor.Registrar(
            AcoesDeAuditoria.ImportacaoCriada, empresaId, importacao.Id,
            MontadorDeImportacao.Cortar($"{importacao.ArquivoExtrato} + {importacao.ArquivoLancamentos}", 500));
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

        if (importacao.Estado == EstadoImportacao.NaFila)
        {
            await PublicarAsync(importacao, new PedidoNaFila(extrato, lancamentos, parametros.DiasTolerancia, parametros.SimilaridadeMinima), cancelamento);
            LogImportacaoNaFila(log, importacao.Id, empresaId);
            return new(SituacaoImportacao.Enfileirada, importacao);
        }

        await categorizacao.CategorizarSemFalharAsync(empresaId, importacao.Id, cancelamento);
        LogImportacaoGravada(
            log, importacao.Id, empresaId, importacao.TotalMovimentos, importacao.Exatos,
            importacao.Provaveis, importacao.TotalAlertas);
        return new(SituacaoImportacao.Criada, importacao);
    }

    /// <summary>
    /// Publica depois de gravar: assim o resultado sempre encontra a importação no banco.
    /// Se a fila estiver fora do ar, a importação fica como Falhou e o arquivo pode ser reenviado.
    /// </summary>
    private async Task PublicarAsync(Importacao importacao, PedidoNaFila pedido, CancellationToken cancelamento)
    {
        try
        {
            await fila.PublicarAsync(importacao.Id, pedido, cancelamento);
        }
        catch (FilaIndisponivelException)
        {
            importacao.Estado = EstadoImportacao.Falhou;
            importacao.Erro = "Não foi possível colocar o arquivo na fila. Envie de novo.";
            await banco.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Log gerado em tempo de compilação ([LoggerMessage]): não monta nada se o nível estiver desligado.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Information,
        Message = "Importação {ImportacaoId} da empresa {EmpresaId}: {Movimentos} movimentos, {Exatos} exatos, {Provaveis} prováveis, {Alertas} alertas")]
    private static partial void LogImportacaoGravada(
        ILogger log, Guid importacaoId, Guid empresaId, int movimentos, int exatos, int provaveis, int alertas);

    [LoggerMessage(Level = LogLevel.Information, Message = "Importação {ImportacaoId} da empresa {EmpresaId} foi para a fila")]
    private static partial void LogImportacaoNaFila(ILogger log, Guid importacaoId, Guid empresaId);

    private static bool ViolouIndiceUnico(DbUpdateException erro) =>
        erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private Task<Guid?> IdDaImportacaoRepetida(Guid contaId, string hashExtrato, CancellationToken cancelamento) =>
        banco.Importacoes
            .Where(i => i.ContaBancariaId == contaId && i.HashExtrato == hashExtrato && i.Estado != EstadoImportacao.Falhou)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancelamento);

    private static async Task<ArquivoEnviado> LerAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, cancelamento);
        return new ArquivoEnviado(Path.GetFileName(arquivo.FileName), memoria.ToArray());
    }

    /// <summary>SHA-256: a "impressão digital" do arquivo. Mesmo conteúdo = mesmo hash.</summary>
    private static string Hash(byte[] conteudo) => Convert.ToHexStringLower(SHA256.HashData(conteudo));
}
