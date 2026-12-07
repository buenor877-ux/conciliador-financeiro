using System.Globalization;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Servicos;

/// <summary>Junta os dados do mês e faz as contas do fechamento (RF11). Tudo em decimal (RNF01).</summary>
public sealed class ServicoDeFechamento(
    ConciliadorDbContext banco, ConsultasDeFechamento consultas, TimeProvider relogio)
{
    public const string SemCategoria = "Sem categoria";
    public const string Conciliado = "Conciliado";
    public const string AConfirmar = "A confirmar";
    public const string SemPar = "Sem par";

    /// <summary>
    /// Linhas que o Excel aceita. Com 50 mil o motor leva 12 s e 160 MB; com 250 mil, 80 s e 600 MB,
    /// o que trava um computador modesto. O PDF não tem esse limite.
    /// </summary>
    public const int MaximoNoExcel = 100_000;

    public static bool CabeNoExcel(Fechamento fechamento) =>
        fechamento.Movimentos.Count + fechamento.LancamentosSemPar.Count <= MaximoNoExcel;

    // O Brasil não tem horário de verão desde 2019.
    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);

    /// <summary>O mês pedido; sem pedido, o mais recente com extrato; sem extrato, o mês atual.</summary>
    public async Task<DateOnly> MesPadraoAsync(Guid empresaId, CancellationToken cancelamento)
    {
        var meses = await consultas.MesesAsync(empresaId, cancelamento);
        var hoje = relogio.GetUtcNow().ToOffset(Brasilia);
        return meses.Count > 0 && TentarLerMes(meses[0], out var ultimo)
            ? ultimo
            : new DateOnly(hoje.Year, hoje.Month, 1);
    }

    /// <summary>Lê "2026-11".</summary>
    public static bool TentarLerMes(string texto, out DateOnly mes) =>
        DateOnly.TryParseExact(texto, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out mes)
        && mes.Year is >= 1900 and < 9999;

    public async Task<Fechamento?> MontarAsync(Guid empresaId, DateOnly mes, CancellationToken cancelamento)
    {
        var empresa = await banco.Empresas.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == empresaId, cancelamento);
        if (empresa is null)
        {
            return null;
        }

        var contas = await banco.ContasBancarias.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId)
            .ToDictionaryAsync(c => c.Id, NomeDaConta, cancelamento);

        var movimentos = (await consultas.MovimentosAsync(empresaId, mes.Year, mes.Month, cancelamento))
            .Select(m => new MovimentoDoMes(
                m.Data, contas[m.ContaId], m.Descricao, m.Valor,
                Situacao(m.Situacao), m.Categoria, Origem(m.Origem), m.Lancamento))
            .OrderBy(m => m.Data).ThenBy(m => m.Conta, StringComparer.Ordinal)
            .ThenBy(m => m.Descricao, StringComparer.Ordinal)
            .ToList();

        var semPar = (await consultas.LancamentosSemParAsync(empresaId, mes.Year, mes.Month, cancelamento))
            .Select(l => new LancamentoDoMes(l.Data, contas[l.ContaId], l.Descricao, l.Valor))
            .ToList();

        var alertas = (await consultas.AlertasAsync(empresaId, mes.Year, mes.Month, cancelamento))
            .Select(a => new AlertaDoMes(
                a.Tipo == nameof(TipoAlerta.Duplicidade) ? "Duplicidade" : "Valor divergente",
                a.Data, contas[a.ContaId], a.Descricao, a.Valor, a.Mensagem))
            .ToList();

        var agora = relogio.GetUtcNow().ToOffset(Brasilia);
        return new Fechamento(
            empresa.Nome,
            FormatarCnpj(empresa.Cnpj),
            mes.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            agora.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            Totais(movimentos, semPar.Count, alertas.Count),
            PorConta(movimentos),
            PorCategoria(movimentos),
            movimentos,
            semPar,
            alertas);
    }

    public static TotaisDoMes Totais(IReadOnlyList<MovimentoDoMes> movimentos, int semParLancamentos, int alertas)
    {
        var entradas = Entradas(movimentos);
        var saidas = Saidas(movimentos);
        return new TotaisDoMes(
            movimentos.Count,
            entradas,
            saidas,
            entradas + saidas,
            movimentos.Count(m => m.Situacao == Conciliado),
            movimentos.Count(m => m.Situacao == AConfirmar),
            movimentos.Count(m => m.Situacao == SemPar),
            semParLancamentos,
            alertas);
    }

    public static IReadOnlyList<ContaNoMes> PorConta(IReadOnlyList<MovimentoDoMes> movimentos) =>
        movimentos.GroupBy(m => m.Conta)
            .Select(g => new ContaNoMes(
                g.Key, g.Count(), Entradas(g), Saidas(g), g.Count(m => m.Situacao == SemPar)))
            .OrderBy(c => c.Conta, StringComparer.Ordinal)
            .ToList();

    /// <summary>Da categoria que mais movimentou para a que menos; "Sem categoria" no fim.</summary>
    public static IReadOnlyList<CategoriaNoMes> PorCategoria(IReadOnlyList<MovimentoDoMes> movimentos) =>
        movimentos.GroupBy(m => m.Categoria ?? SemCategoria)
            .Select(g => new CategoriaNoMes(
                g.Key, g.Count(), Entradas(g), Saidas(g), g.Count(m => m.Origem == "sugerida")))
            .OrderBy(c => c.Categoria == SemCategoria)
            .ThenByDescending(c => c.Entradas - c.Saidas)
            .ThenBy(c => c.Categoria, StringComparer.Ordinal)
            .ToList();

    private static decimal Entradas(IEnumerable<MovimentoDoMes> movimentos) =>
        movimentos.Where(m => m.Valor > 0).Sum(m => m.Valor);

    private static decimal Saidas(IEnumerable<MovimentoDoMes> movimentos) =>
        movimentos.Where(m => m.Valor < 0).Sum(m => m.Valor);

    private static string Situacao(string? situacao) => situacao switch
    {
        nameof(SituacaoConciliacao.Conciliada) => Conciliado,
        nameof(SituacaoConciliacao.Sugerida) => AConfirmar,
        _ => SemPar,
    };

    private static string? Origem(string? origem) => origem switch
    {
        nameof(OrigemCategoria.Manual) => "à mão",
        nameof(OrigemCategoria.Regra) => "regra",
        nameof(OrigemCategoria.Sugestao) => "sugerida",
        _ => null,
    };

    private static string NomeDaConta(ContaBancaria conta)
    {
        var numero = $"{conta.Banco} · {conta.Agencia} / {conta.Numero}";
        return string.IsNullOrWhiteSpace(conta.Apelido) ? numero : $"{conta.Apelido} ({numero})";
    }

    private static string FormatarCnpj(string cnpj) => cnpj.Length == 14
        ? $"{cnpj[..2]}.{cnpj[2..5]}.{cnpj[5..8]}/{cnpj[8..12]}-{cnpj[12..]}"
        : cnpj;
}
