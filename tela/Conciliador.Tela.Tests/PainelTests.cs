using System.Net;
using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components.Pages;
using Conciliador.Tela.Tests.Apoio;

namespace Conciliador.Tela.Tests;

/// <summary>Painel da conciliação (RF08): placar, confirmar, rejeitar, desfazer e conciliar à mão.</summary>
public class PainelTests : TesteDeTela
{
    private IRenderedComponent<Painel> AbrirPainel() => Render<Painel>(p => p
        .Add(x => x.EmpresaId, ApiFalsa.EmpresaId)
        .Add(x => x.ImportacaoId, ApiFalsa.ImportacaoId));

    [Fact]
    public async Task Placar_mostra_o_andamento_da_conciliacao()
    {
        await Logar(Perfis.Analista);

        var painel = AbrirPainel();

        Assert.Equal("1", painel.Find("#total-conciliados strong").TextContent);
        Assert.Equal("1", painel.Find("#total-a-confirmar strong").TextContent);
        Assert.Equal("2", painel.Find("#total-pendentes-extrato strong").TextContent);
        Assert.Equal("2", painel.Find("#total-pendentes-lancamentos strong").TextContent);
        Assert.Equal("1", painel.Find("#total-alertas strong").TextContent); // 1 dos 2 já foi resolvido
        Assert.Contains("1 de 4 movimentos", painel.Markup);
    }

    [Fact]
    public async Task Confirmar_um_provavel_chama_a_api_e_atualiza_o_placar()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();

        painel.Find($"#par-{ApiFalsa.ParProvavel} button.principal").Click();

        Assert.Contains($"confirmar {ApiFalsa.ParProvavel}", Api.Chamadas);
        Assert.Equal("2", painel.Find("#total-conciliados strong").TextContent);
        Assert.Equal("0", painel.Find("#total-a-confirmar strong").TextContent);
        Assert.Contains("Par confirmado.", painel.Markup);
    }

    [Fact]
    public async Task Rejeitar_um_provavel_desfaz_o_par()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();

        painel.Find($"#par-{ApiFalsa.ParProvavel} button.perigo").Click();

        Assert.Contains($"desfazer {ApiFalsa.ParProvavel}", Api.Chamadas);
        Assert.Contains("Par rejeitado", painel.Markup);
    }

    [Fact]
    public async Task Confirmar_todos_confirma_cada_provavel()
    {
        await Logar(Perfis.Administrador);
        var painel = AbrirPainel();

        painel.Find("#confirmar-todos").Click();

        Assert.Single(Api.Chamadas, c => c.StartsWith("confirmar"));
        Assert.Contains("1 pares confirmados.", painel.Markup);
    }

    [Fact]
    public async Task Conciliar_a_mao_mostra_a_diferenca_e_manda_os_dois_ids()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();
        painel.Find("#aba-pendentes").Click();

        painel.Find($"#movimento-{ApiFalsa.MovimentoJuros} input").Change(true);
        painel.Find($"#lancamento-{ApiFalsa.LancamentoJuros} input").Change(true);

        Assert.Contains("-R$ 100,00 · diferença de -R$ 5,30", painel.Find("#barra-manual").TextContent);
        painel.Find("#conciliar-a-mao").Click();

        Assert.Contains($"manual {ApiFalsa.MovimentoJuros} {ApiFalsa.LancamentoJuros}", Api.Chamadas);
        Assert.Equal("1", painel.Find("#total-pendentes-extrato strong").TextContent);
        Assert.Empty(painel.FindAll("#barra-manual"));
    }

    [Fact]
    public async Task Com_um_movimento_escolhido_o_lancamento_de_valor_mais_proximo_sobe()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();
        painel.Find("#aba-pendentes").Click();

        painel.Find($"#movimento-{ApiFalsa.MovimentoJuros} input").Change(true);

        var primeiraLinha = painel.FindAll("table.pendentes")[1].QuerySelector("tbody tr")!;
        Assert.Equal($"lancamento-{ApiFalsa.LancamentoJuros}", primeiraLinha.Id);
    }

    [Fact]
    public async Task Leitor_ve_o_painel_mas_nao_tem_botoes_de_acao()
    {
        await Logar(Perfis.Leitor);
        var painel = AbrirPainel();

        Assert.Empty(painel.FindAll("#secao-confirmar button"));
        painel.Find("#aba-pendentes").Click();
        Assert.Empty(painel.FindAll("input[type=radio]"));
        painel.Find("#aba-conciliados").Click();
        Assert.Empty(painel.FindAll("#secao-conciliados button"));
    }

    [Fact]
    public async Task Desfazer_um_par_conciliado_chama_a_api()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();
        painel.Find("#aba-conciliados").Click();

        painel.Find($"#par-{ApiFalsa.ParExato} button").Click();

        Assert.Contains($"desfazer {ApiFalsa.ParExato}", Api.Chamadas);
    }

    [Fact]
    public async Task Alertas_resolvidos_aparecem_marcados()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();

        painel.Find("#aba-alertas").Click();

        var itens = painel.FindAll(".lista-alertas li");
        Assert.Equal(2, itens.Count);
        Assert.Single(itens, i => i.ClassList.Contains("resolvido"));
    }

    [Fact]
    public async Task Sessao_vencida_volta_ao_login_e_apaga_a_sessao()
    {
        await Logar(Perfis.Analista);
        Api.FalharCom = Erro(HttpStatusCode.Unauthorized, "Sessão acabou");

        AbrirPainel();

        Assert.EndsWith("/login", Navegacao.Uri);
        Assert.Null(Armazenamento.Guardada);
        Assert.False(Sessao.EstaLogado);
    }

    [Fact]
    public async Task Erro_da_api_aparece_na_tela()
    {
        await Logar(Perfis.Analista);
        var painel = AbrirPainel();
        Api.FalharCom = Erro(HttpStatusCode.Conflict, "Este par já está conciliado.");

        painel.Find($"#par-{ApiFalsa.ParProvavel} button.principal").Click();

        Assert.Equal("Este par já está conciliado.", painel.Find(".mensagem.erro").TextContent);
    }
}
