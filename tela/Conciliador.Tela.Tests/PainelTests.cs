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
    public async Task Confirmar_todos_faz_um_pedido_so()
    {
        await Logar(Perfis.Administrador);
        var painel = AbrirPainel();

        painel.Find("#confirmar-todos").Click();

        Assert.Single(Api.Chamadas, c => c.StartsWith("confirmar"));
        Assert.Contains("confirmar todas", Api.Chamadas);
        Assert.Contains("1 pares confirmados.", painel.Markup);
        Assert.Equal("0", painel.Find("#total-a-confirmar strong").TextContent);
    }

    [Fact]
    public async Task Importacao_na_fila_mostra_processando_e_atualiza_sozinha()
    {
        await Logar(Perfis.Analista);
        var pronta = Api.Importacoes[0];
        Api.Importacoes[0] = pronta with { Estado = EstadoImportacao.NaFila };

        var painel = AbrirPainel();

        Assert.Contains("Processando em segundo plano", painel.Find("#processando").TextContent);
        Assert.Empty(painel.FindAll("#total-conciliados"));
        Assert.DoesNotContain("pares", Api.Chamadas);

        Api.Importacoes[0] = pronta; // o motor terminou

        painel.WaitForAssertion(() => Assert.Equal("1", painel.Find("#total-conciliados strong").TextContent));
        Assert.Empty(painel.FindAll("#processando"));
    }

    [Fact]
    public async Task Importacao_que_falhou_mostra_o_motivo()
    {
        await Logar(Perfis.Analista);
        Api.Importacoes[0] = Api.Importacoes[0] with { Estado = EstadoImportacao.Falhou, Erro = "OFX sem transações." };

        var painel = AbrirPainel();

        Assert.Contains("OFX sem transações.", painel.Find("#falhou").TextContent);
        Assert.Empty(painel.FindAll("#total-conciliados"));
    }

    [Fact]
    public async Task Listas_grandes_aparecem_de_cem_em_cem()
    {
        await Logar(Perfis.Analista);
        Api.Pendencias.Clear();
        Api.Pendencias.AddRange(Enumerable.Range(1, 250).Select(n =>
            new Pendencia(Pendencia.DoExtrato, Guid.NewGuid(), $"E{n}", new DateOnly(2026, 11, 5), -n, $"LINHA {n}")));
        var painel = AbrirPainel();
        painel.Find("#aba-pendentes").Click();

        Assert.Equal(100, painel.FindAll("table.pendentes tbody tr").Count);
        Assert.Contains("Mostrando 100 de 250", painel.Markup);

        painel.Find(".mostrar-mais button").Click();

        Assert.Equal(200, painel.FindAll("table.pendentes tbody tr").Count);
        Assert.Equal("250", painel.Find("#total-pendentes-extrato strong").TextContent);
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
