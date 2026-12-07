using System.Net;
using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components.Compartilhado;
using Conciliador.Tela.Components.Pages;
using Conciliador.Tela.Tests.Apoio;

namespace Conciliador.Tela.Tests;

/// <summary>Aba "Categorias" do painel e área de regras da empresa (RF09 e RF10).</summary>
public class CategoriasTests : TesteDeTela
{
    private static readonly string Tarifa = $"#linha-{ApiFalsa.MovimentoTarifa}";
    private static readonly string Energia = $"#linha-{ApiFalsa.MovimentoJuros}";

    private IRenderedComponent<AbaDeCategorias> AbrirAba() => Render<AbaDeCategorias>(p => p
        .Add(x => x.EmpresaId, ApiFalsa.EmpresaId)
        .Add(x => x.ImportacaoId, ApiFalsa.ImportacaoId));

    private IRenderedComponent<RegrasDaEmpresa> AbrirRegras() =>
        Render<RegrasDaEmpresa>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));

    [Fact]
    public async Task O_painel_so_carrega_as_categorias_quando_a_aba_e_aberta()
    {
        await Logar(Perfis.Analista);
        var painel = Render<Painel>(p => p
            .Add(x => x.EmpresaId, ApiFalsa.EmpresaId)
            .Add(x => x.ImportacaoId, ApiFalsa.ImportacaoId));
        Assert.DoesNotContain("movimentos", Api.Chamadas);

        painel.Find("#aba-categorias").Click();

        Assert.Contains("movimentos", Api.Chamadas);
        Assert.Contains("1 de 2 linhas do extrato com categoria", painel.Find("#secao-categorias").TextContent);
    }

    [Fact]
    public async Task Escolher_a_categoria_salva_e_mostra_como_a_mao()
    {
        await Logar(Perfis.Analista);
        var aba = AbrirAba();

        aba.Find($"{Tarifa} select").Change(ApiFalsa.CategoriaTarifas.ToString());

        Assert.Contains($"categoria {ApiFalsa.MovimentoTarifa} {ApiFalsa.CategoriaTarifas}", Api.Chamadas);
        Assert.Contains("à mão", aba.Find(Tarifa).TextContent);
        Assert.Contains("Categoria salva. Agora são 0 por regra e 1 sugeridas.", aba.Markup);
    }

    [Fact]
    public async Task Confirmar_uma_sugestao_vira_escolha_manual()
    {
        await Logar(Perfis.Analista);
        var aba = AbrirAba();
        Assert.Contains("sugerida 82%", aba.Find(Energia).TextContent);

        aba.Find($"{Energia} button").Click();

        Assert.Contains($"categoria {ApiFalsa.MovimentoJuros} {ApiFalsa.CategoriaOutras}", Api.Chamadas);
        Assert.Contains("à mão", aba.Find(Energia).TextContent);
    }

    [Fact]
    public async Task Sem_categoria_desfaz_a_escolha_e_reaplicar_avisa_quando_o_motor_caiu()
    {
        await Logar(Perfis.Analista);
        var aba = AbrirAba();

        aba.Find($"{Energia} select").Change(string.Empty);
        Api.Resultado = new ResultadoDaCategorizacao(1, 0, true);
        aba.Find("#categorizar").Click();

        Assert.Contains($"limpar categoria {ApiFalsa.MovimentoJuros}", Api.Chamadas);
        Assert.Contains("categorizar", Api.Chamadas);
        Assert.Contains("O motor está fora do ar", aba.Markup);
    }

    [Fact]
    public async Task Filtro_mostra_so_o_que_falta_ou_so_as_sugestoes()
    {
        await Logar(Perfis.Analista);
        var aba = AbrirAba();

        aba.Find("#filtro-categorias").Change("sem");
        Assert.Single(aba.FindAll("tbody tr"));
        Assert.NotEmpty(aba.FindAll(Tarifa));

        aba.Find("#filtro-categorias").Change("sugeridas");
        Assert.NotEmpty(aba.FindAll(Energia));
        Assert.Empty(aba.FindAll(Tarifa));

        aba.Find("#filtro-categorias").Change(string.Empty);
        Assert.Equal(2, aba.FindAll("tbody tr").Count);
    }

    [Fact]
    public async Task Leitor_ve_as_categorias_sem_botoes()
    {
        await Logar(Perfis.Leitor);

        var aba = AbrirAba();
        var regras = AbrirRegras();

        Assert.Contains("Outras", aba.Find(Energia).TextContent);
        Assert.Empty(aba.FindAll("tbody select"));
        Assert.Empty(aba.FindAll("button"));
        Assert.Empty(regras.FindAll("#criar-regra"));
    }

    [Fact]
    public async Task Criar_e_remover_regra_e_criar_categoria()
    {
        await Logar(Perfis.Analista);
        var regras = AbrirRegras();

        regras.Find("#regra-texto").Change("TARIFA");
        regras.Find("#regra-categoria").Change(ApiFalsa.CategoriaTarifas.ToString());
        regras.Find("#criar-regra").Click();

        Assert.Contains($"criar regra TARIFA {ApiFalsa.CategoriaTarifas}", Api.Chamadas);
        Assert.Contains("Regra criada.", regras.Markup);
        var criada = Assert.Single(Api.Regras);

        regras.Find($"#regra-{criada.Id} button").Click();
        Assert.Contains($"remover regra {criada.Id}", Api.Chamadas);
        Assert.Contains("Nenhuma regra cadastrada.", regras.Markup);

        regras.Find("#categoria-nome").Change("Viagens");
        regras.Find("#criar-categoria").Click();
        Assert.Contains("criar categoria Viagens", Api.Chamadas);
        Assert.Contains("Categoria criada.", regras.Markup);
    }

    [Fact]
    public async Task Erro_da_api_aparece_na_tela()
    {
        await Logar(Perfis.Analista);
        var regras = AbrirRegras();
        Api.FalharCom = Erro(HttpStatusCode.Conflict, "Já existe uma regra com este texto.");

        regras.Find("#criar-regra").Click();

        Assert.Contains("Já existe uma regra com este texto.", regras.Markup);
    }
}
