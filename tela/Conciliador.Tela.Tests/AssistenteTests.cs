using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components.Pages;
using Conciliador.Tela.Tests.Apoio;

namespace Conciliador.Tela.Tests;

/// <summary>Assistente com IA (RF17): o botão no alerta, a resposta e o que saiu para a IA.</summary>
public class AssistenteTests : TesteDeTela
{
    private IRenderedComponent<Painel> AbrirAlertas()
    {
        var painel = Render<Painel>(p => p
            .Add(x => x.EmpresaId, ApiFalsa.EmpresaId)
            .Add(x => x.ImportacaoId, ApiFalsa.ImportacaoId));
        painel.Find("#aba-alertas").Click();
        return painel;
    }

    [Fact]
    public async Task Explicar_mostra_a_resposta_e_o_texto_enviado()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirAlertas();
        var alerta = Api.Alertas[0].Id;

        painel.Find($"#explicar-{alerta}").Click();

        var caixa = painel.Find($"#explicacao-{alerta}");
        Assert.Contains($"explicar {alerta}", Api.Chamadas);
        Assert.Contains("tarifa do pacote", caixa.TextContent);
        Assert.Contains("O que foi enviado para a IA", caixa.TextContent);
        Assert.DoesNotContain("alterou uma etiqueta", caixa.TextContent);
        Assert.Empty(painel.FindAll($"#explicar-{alerta}"));
    }

    [Fact]
    public async Task Avisa_quando_a_ia_mexe_na_etiqueta()
    {
        Api.Explicacao = new ExplicacaoDaIa("Pergunte ao [nome_1].", "...", true);
        await Logar(Perfis.Administrador);
        var painel = AbrirAlertas();

        painel.Find($"#explicar-{Api.Alertas[0].Id}").Click();

        Assert.Contains("alterou uma etiqueta", painel.Markup);
    }

    [Fact]
    public async Task Leitor_e_alerta_resolvido_nao_tem_o_botao()
    {
        await Logar(Perfis.Leitor);
        var painel = AbrirAlertas();

        Assert.DoesNotContain("Explicar com IA", painel.Markup);
    }
}
