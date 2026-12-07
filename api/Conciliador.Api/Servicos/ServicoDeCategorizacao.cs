using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Servicos;

/// <summary>
/// Dá categoria às linhas do extrato de uma importação (ADR 0025):
/// 1. o que a pessoa escolheu à mão não muda; 2. aplica as regras da empresa (RF09);
/// 3. para o resto, pede ao motor uma sugestão aprendida com as correções anteriores (RF10).
/// </summary>
public sealed partial class ServicoDeCategorizacao(
    ConciliadorDbContext banco,
    IClienteMotor motor,
    ILogger<ServicoDeCategorizacao> log)
{
    /// <summary>Mesmo limite do motor. Valem as correções mais recentes.</summary>
    private const int MaximoDeExemplos = 10_000;

    public async Task<ResultadoDaCategorizacao> CategorizarAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        await TravarAsync(banco, importacaoId, cancelamento);

        var movimentos = await banco.Movimentos.AsNoTracking()
            .Where(m => m.EmpresaId == empresaId && m.ImportacaoId == importacaoId
                        && !banco.Categorizacoes.Any(c => c.MovimentoId == m.Id && c.Origem == OrigemCategoria.Manual))
            .Select(m => new { m.Id, m.Descricao, m.Valor })
            .ToListAsync(cancelamento);

        // A regra com o texto mais comprido é a mais específica: ela ganha.
        var regras = (await banco.RegrasDeCategoria.AsNoTracking()
                .Where(r => r.EmpresaId == empresaId)
                .ToListAsync(cancelamento))
            .Select(r => (Texto: TextoDeRegra.Normalizar(r.Texto), r.CategoriaId, r.CriadaEm))
            .OrderByDescending(r => r.Texto.Length).ThenBy(r => r.CriadaEm)
            .ToList();

        var novas = new List<Categorizacao>();
        var semRegra = new List<LinhaParaCategorizar>();
        foreach (var movimento in movimentos)
        {
            var texto = TextoDeRegra.Normalizar(movimento.Descricao);
            var regra = regras.FirstOrDefault(r => texto.Contains(r.Texto, StringComparison.Ordinal));
            if (regra.Texto is null)
            {
                semRegra.Add(new LinhaParaCategorizar(movimento.Id.ToString(), movimento.Descricao, movimento.Valor > 0));
            }
            else
            {
                novas.Add(Nova(empresaId, importacaoId, movimento.Id, regra.CategoriaId, OrigemCategoria.Regra, null));
            }
        }

        var porRegra = novas.Count;
        var indisponivel = false;
        try
        {
            novas.AddRange(await SugerirAsync(empresaId, importacaoId, semRegra, cancelamento));
        }
        catch (Exception erro) when (erro is MotorIndisponivelException or ArquivoRecusadoException)
        {
            LogSemSugestoes(log, erro, importacaoId);
            indisponivel = true;
        }

        await banco.Categorizacoes
            .Where(c => c.EmpresaId == empresaId && c.ImportacaoId == importacaoId && c.Origem != OrigemCategoria.Manual)
            .ExecuteDeleteAsync(cancelamento);
        await GravadorEmLote.GravarCategorizacoesAsync(banco, novas, cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new ResultadoDaCategorizacao(porRegra, novas.Count - porRegra, indisponivel);
    }

    /// <summary>
    /// Usada logo depois de importar: a conciliação já está gravada, então um erro aqui
    /// não pode derrubar a importação. A pessoa pode pedir as categorias de novo pela tela.
    /// </summary>
    public async Task CategorizarSemFalharAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento)
    {
        try
        {
            await CategorizarAsync(empresaId, importacaoId, cancelamento);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            LogFalhaAoCategorizar(log, erro, importacaoId);
        }
    }

    /// <summary>
    /// Trava a importação até o fim da transação: duas pessoas mexendo nas categorias
    /// ao mesmo tempo passam uma de cada vez.
    /// </summary>
    public static Task TravarAsync(ConciliadorDbContext banco, Guid importacaoId, CancellationToken cancelamento) =>
        banco.Database.ExecuteSqlAsync($"SELECT 1 FROM importacoes WHERE id = {importacaoId} FOR UPDATE", cancelamento);

    private async Task<IEnumerable<Categorizacao>> SugerirAsync(
        Guid empresaId, Guid importacaoId, List<LinhaParaCategorizar> linhas, CancellationToken cancelamento)
    {
        if (linhas.Count == 0)
        {
            return [];
        }

        // Só as correções desta empresa: o aprendizado de uma não vaza para outra (RNF02).
        var exemplos = await banco.Categorizacoes.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId && c.Origem == OrigemCategoria.Manual)
            .OrderByDescending(c => c.MovimentoId) // Guid v7: começa pela data
            .Take(MaximoDeExemplos)
            .Join(banco.Movimentos, c => c.MovimentoId, m => m.Id,
                (c, m) => new { m.Descricao, m.Valor, c.CategoriaId })
            .ToListAsync(cancelamento);
        if (exemplos.Count == 0)
        {
            return [];
        }

        var sugestoes = await motor.CategorizarAsync(
            new PedidoDeCategorias(
                exemplos.Select(e => new ExemploCorrigido(e.Descricao, e.Valor > 0, e.CategoriaId.ToString())).ToList(),
                linhas),
            cancelamento);

        // O que o motor devolve é conferido: só vale linha pedida e categoria que veio nos exemplos.
        var pedidas = linhas.Select(l => l.Id).ToHashSet(StringComparer.Ordinal);
        var conhecidas = exemplos.Select(e => e.CategoriaId).ToHashSet();
        return sugestoes
            .Where(s => pedidas.Remove(s.Id))
            .Select(s => (Linha: Guid.Parse(s.Id), Valida: Guid.TryParse(s.Categoria, out var id), Categoria: id, s.Confianca))
            .Where(s => s.Valida && conhecidas.Contains(s.Categoria))
            .Select(s => Nova(
                empresaId, importacaoId, s.Linha, s.Categoria, OrigemCategoria.Sugestao,
                Math.Clamp(s.Confianca, 0, 100)))
            .ToList();
    }

    private static Categorizacao Nova(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid categoriaId, OrigemCategoria origem, decimal? confianca) =>
        new()
        {
            EmpresaId = empresaId,
            ImportacaoId = importacaoId,
            MovimentoId = movimentoId,
            CategoriaId = categoriaId,
            Origem = origem,
            Confianca = confianca,
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Importação {ImportacaoId}: sem sugestões do motor; só as regras foram aplicadas")]
    private static partial void LogSemSugestoes(ILogger log, Exception erro, Guid importacaoId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Importação {ImportacaoId}: falha ao categorizar")]
    private static partial void LogFalhaAoCategorizar(ILogger log, Exception erro, Guid importacaoId);
}
