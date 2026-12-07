using System.Net;
using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components.Pages;
using Conciliador.Tela.Tests.Apoio;

namespace Conciliador.Tela.Tests;

/// <summary>Página do fechamento: números do mês, download e painel.</summary>
public class FechamentoTests : TesteDeTela
{
    private IRenderedComponent<Fechamento> Abrir() =>
        Render<Fechamento>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));

    [Fact]
    public async Task Mostra_o_mes_mais_recente_com_os_numeros_e_o_painel()
    {
        await Logar(Perfis.Leitor);

        var pagina = Abrir();

        Assert.Contains("fechamento 2026-11", Api.Chamadas);
        Assert.Equal(["novembro de 2026", "outubro de 2026"], pagina.FindAll("#mes option").Select(o => o.TextContent));
        Assert.Contains("R$ 1.500,00", pagina.Find(".placar").TextContent);
        Assert.Contains("-R$ 543,04", pagina.Find(".placar").TextContent);
        Assert.Contains("Tarifas bancárias", pagina.Find("#categorias").TextContent);
        Assert.Equal(Api.EnderecoDoPainel, pagina.Find("iframe").GetAttribute("src"));
    }

    [Fact]
    public async Task Trocar_o_mes_busca_o_outro_fechamento()
    {
        await Logar(Perfis.Analista);
        var pagina = Abrir();

        pagina.Find("#mes").Change("2026-10");

        Assert.Equal("fechamento 2026-10", Api.Chamadas[^1]);
    }

    [Theory]
    [InlineData("excel", "xlsx")]
    [InlineData("pdf", "pdf")]
    public async Task Baixar_busca_o_arquivo_e_entrega_ao_navegador(string formato, string extensao)
    {
        await Logar(Perfis.Leitor);
        var modulo = JSInterop.SetupModule("./Components/Pages/Fechamento.razor.js");
        modulo.Mode = JSRuntimeMode.Loose;
        var pagina = Abrir();

        pagina.Find($"#{formato}").Click();

        Assert.Contains($"baixar {formato} 2026-11", Api.Chamadas);
        pagina.WaitForAssertion(() => Assert.Equal(
            $"fechamento-2026-11.{extensao}", Assert.Single(modulo.Invocations["baixar"]).Arguments[0]));
    }

    [Fact]
    public async Task Erro_ao_baixar_vira_mensagem()
    {
        await Logar(Perfis.Leitor);
        var pagina = Abrir();
        Api.FalharCom = Erro(HttpStatusCode.ServiceUnavailable, "O motor está fora do ar.");

        pagina.Find("#excel").Click();

        Assert.Equal("O motor está fora do ar.", pagina.Find(".mensagem.erro").TextContent);
    }

    [Fact]
    public async Task Sem_painel_avisa_e_nao_desenha_o_quadro()
    {
        await Logar(Perfis.Leitor);
        Api.EnderecoDoPainel = null;

        var pagina = Abrir();

        Assert.Empty(pagina.FindAll("iframe"));
        Assert.Contains("não está disponível", pagina.Find("#painel").TextContent);
    }

    [Fact]
    public async Task Sem_extrato_nao_ha_o_que_fechar()
    {
        await Logar(Perfis.Leitor);
        Api.Meses.Clear();

        var pagina = Abrir();

        Assert.Contains("Nenhum extrato", pagina.Find(".vazio").TextContent);
        Assert.Empty(pagina.FindAll("#excel"));
    }
}
