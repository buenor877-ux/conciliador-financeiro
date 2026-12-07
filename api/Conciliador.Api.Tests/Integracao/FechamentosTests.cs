using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Controllers;
using Conciliador.Api.Motor;
using Conciliador.Api.Tests.Apoio;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// RF11, o fechamento do mês. Extrato do motor falso, em novembro de 2026:
/// +1500,00 (conciliado), -1993,14 (a confirmar) e -49,90 (sem par).
/// No financeiro sobra um recebimento de 800,00.
/// </summary>
[Collection("api")]
public sealed class FechamentosTests : IDisposable
{
    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _admin;

    public FechamentosTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _admin = fabrica.ClienteAdmin();
    }

    public void Dispose() => _fabrica.Motor.Restaurar();

    [Fact]
    public async Task Resumo_soma_o_mes_por_conta_e_por_categoria()
    {
        var (empresa, conta) = await EmpresaComConta();
        var categorias = await _admin.GetFromJsonAsync<List<CategoriaResposta>>($"/empresas/{empresa}/categorias", Json.Opcoes);
        var tarifas = categorias!.Single(c => c.Nome == "Tarifas bancárias").Id;
        await _admin.PostAsJsonAsync($"/empresas/{empresa}/regras", new NovaRegra("TARIFA", tarifas));
        await Importar(empresa, conta);

        var resumo = await Resumo(empresa, "2026-11");
        var meses = await _admin.GetFromJsonAsync<List<string>>($"/empresas/{empresa}/fechamentos", Json.Opcoes);

        Assert.Equal(["2026-11"], meses!);
        Assert.Equal(new TotaisDoMes(3, 1500.00m, -2043.04m, -543.04m, 1, 1, 1, 1, 0), resumo.Resumo);
        Assert.Equal(
            new ContaNoMes("Conta movimento (341 · 1234 / 56789-0)", 3, 1500.00m, -2043.04m, 1),
            Assert.Single(resumo.Contas));
        Assert.Equal(
            [
                new CategoriaNoMes("Tarifas bancárias", 1, 0m, -49.90m, 0),
                new CategoriaNoMes("Sem categoria", 2, 1500.00m, -1993.14m, 0),
            ],
            resumo.Categorias);
    }

    [Fact]
    public async Task Extratos_que_se_repetem_nao_contam_duas_vezes()
    {
        var (empresa, conta) = await EmpresaComConta();
        await Importar(empresa, conta);
        await Importar(empresa, conta); // outro arquivo, mesmas linhas

        var resumo = await Resumo(empresa, "2026-11");

        Assert.Equal(new TotaisDoMes(3, 1500.00m, -2043.04m, -543.04m, 1, 1, 1, 1, 0), resumo.Resumo);
    }

    [Fact]
    public async Task Sem_informar_o_mes_vale_o_mais_recente_com_extrato()
    {
        var (empresa, conta) = await EmpresaComConta();
        await Importar(empresa, conta);

        var resumo = await Resumo(empresa, mes: null);
        var vazio = await Resumo(empresa, "2026-01");

        Assert.Equal("2026-11", resumo.Mes);
        Assert.Equal(new TotaisDoMes(0, 0m, 0m, 0m, 0, 0, 0, 0, 0), vazio.Resumo);
        Assert.Empty(vazio.Contas);
    }

    [Theory]
    [InlineData("11/2026")]
    [InlineData("2026-13")]
    [InlineData("novembro")]
    public async Task Mes_mal_escrito_e_recusado(string mes)
    {
        var (empresa, _) = await EmpresaComConta();

        var resposta = await _admin.GetAsync($"/empresas/{empresa}/fechamentos/resumo?mes={Uri.EscapeDataString(mes)}");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Excel_leva_todas_as_linhas_ao_motor()
    {
        var (empresa, conta) = await EmpresaComConta();
        await Importar(empresa, conta);

        var resposta = await _admin.GetAsync($"/empresas/{empresa}/fechamentos/excel?mes=2026-11");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(FechamentosController.TipoExcel, resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("fechamento-2026-11.xlsx", resposta.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal(MotorFalso.Planilha, await resposta.Content.ReadAsByteArrayAsync());
        var enviado = Assert.Single(_fabrica.Motor.Fechamentos);
        Assert.Equal(
            [("PIX REC JOAO", "Conciliado", "Recebimento João"), ("TARIFA PACOTE", "Sem par", null),
                ("PIX ENV LOPES SA", "A confirmar", "Pagamento Lopes S.A.")],
            enviado.Movimentos.Select(m => (m.Descricao, m.Situacao, m.Lancamento)));
        Assert.Equal("Recebimento cliente Ana", Assert.Single(enviado.LancamentosSemPar).Descricao);
        Assert.Matches(@"^\d{2}\.\d{3}\.\d{3}/\d{4}-\d{2}$", enviado.Cnpj);
    }

    [Fact]
    public async Task Excel_com_o_motor_fora_do_ar_responde_503()
    {
        var (empresa, _) = await EmpresaComConta();
        _fabrica.Motor.Falhar(new MotorIndisponivelException("fora do ar"));

        var resposta = await _admin.GetAsync($"/empresas/{empresa}/fechamentos/excel");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
    }

    [Fact]
    public async Task Pdf_sai_pronto_para_baixar()
    {
        var (empresa, conta) = await EmpresaComConta();
        await Importar(empresa, conta);

        var resposta = await _admin.GetAsync($"/empresas/{empresa}/fechamentos/pdf?mes=2026-11");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(FechamentosController.TipoPdf, resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("fechamento-2026-11.pdf", resposta.Content.Headers.ContentDisposition!.FileName);
        var pdf = await resposta.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-"u8.ToArray(), pdf[..5]);
    }

    private async Task<(Guid Empresa, Guid Conta)> EmpresaComConta()
    {
        var empresa = await _admin.CriarEmpresa();
        var conta = await _admin.CriarConta(empresa.Id);
        return (empresa.Id, conta.Id);
    }

    private async Task Importar(Guid empresa, Guid conta)
    {
        var resposta = await _admin.PostAsync(
            $"/empresas/{empresa}/contas/{conta}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    private async Task<FechamentoResposta> Resumo(Guid empresa, string? mes)
    {
        var consulta = mes is null ? "" : $"?mes={mes}";
        return (await _admin.GetFromJsonAsync<FechamentoResposta>(
            $"/empresas/{empresa}/fechamentos/resumo{consulta}", Json.Opcoes))!;
    }
}
