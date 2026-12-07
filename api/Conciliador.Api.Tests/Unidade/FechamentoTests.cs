using Conciliador.Api.Contratos;
using Conciliador.Api.Servicos;
using QuestPDF.Infrastructure;

namespace Conciliador.Api.Tests.Unidade;

public class FechamentoTests
{
    [Theory]
    [InlineData("1234567.8", "R$ 1.234.567,80")]
    [InlineData("-49.9", "R$ -49,90")]
    [InlineData("0", "R$ 0,00")]
    public void Dinheiro_no_formato_brasileiro(string valor, string esperado) =>
        Assert.Equal(esperado, FechamentoEmPdf.Dinheiro(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Nome_do_mes_em_portugues() =>
        Assert.Equal("março de 2026", FechamentoEmPdf.NomeDoMes("2026-03"));

    [Fact]
    public void Contas_somam_em_decimal_sem_perder_centavo()
    {
        var movimentos = Enumerable.Range(0, 10)
            .Select(_ => Movimento(0.10m, ServicoDeFechamento.SemPar))
            .ToList();

        var totais = ServicoDeFechamento.Totais(movimentos, semParLancamentos: 2, alertas: 3);

        Assert.Equal(new TotaisDoMes(10, 1.00m, 0m, 1.00m, 0, 0, 10, 2, 3), totais);
    }

    [Fact]
    public void Pdf_de_um_mes_grande_corta_as_listas_e_nao_falha()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var movimentos = Enumerable.Range(0, FechamentoEmPdf.LinhasPorLista + 100)
            .Select(_ => Movimento(-1m, ServicoDeFechamento.SemPar))
            .ToList();
        var fechamento = new Fechamento(
            "Empresa", "11.222.333/0001-81", "2026-11", "07/12/2026 10:00",
            ServicoDeFechamento.Totais(movimentos, 0, 0),
            ServicoDeFechamento.PorConta(movimentos),
            ServicoDeFechamento.PorCategoria(movimentos),
            movimentos,
            [],
            [new AlertaDoMes("Duplicidade", new DateOnly(2026, 11, 1), "Conta", new string('X', 500), -1m, "Repetido.")]);

        var pdf = FechamentoEmPdf.Gerar(fechamento);

        Assert.Equal("%PDF-"u8.ToArray(), pdf[..5]);
    }

    [Theory]
    [InlineData(ServicoDeFechamento.MaximoNoExcel, true)]
    [InlineData(ServicoDeFechamento.MaximoNoExcel + 1, false)]
    public void Excel_tem_limite_de_linhas(int linhas, bool cabe)
    {
        var movimentos = Enumerable.Repeat(Movimento(1m, ServicoDeFechamento.SemPar), linhas).ToList();
        var fechamento = new Fechamento(
            "Empresa", "cnpj", "2026-11", "agora", new TotaisDoMes(0, 0m, 0m, 0m, 0, 0, 0, 0, 0),
            [], [], movimentos, [], []);

        Assert.Equal(cabe, ServicoDeFechamento.CabeNoExcel(fechamento));
    }

    private static MovimentoDoMes Movimento(decimal valor, string situacao) =>
        new(new DateOnly(2026, 11, 5), "Conta", "Descrição de teste", valor, situacao, null, null, null);
}
