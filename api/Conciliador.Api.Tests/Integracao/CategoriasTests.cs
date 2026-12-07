using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Conciliador.Api.Tests.Apoio;
using Microsoft.Extensions.DependencyInjection;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// RF09 (regras) e RF10 (aprender com as correções). Extrato do motor falso:
/// "PIX REC JOAO" (entrada), "PIX ENV LOPES SA" e "TARIFA PACOTE" (saídas).
/// </summary>
[Collection("api")]
public sealed class CategoriasTests : IDisposable
{
    private const string Tarifa = "TARIFA PACOTE";

    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _admin;

    public CategoriasTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _fabrica.Fila.Restaurar();
        _admin = fabrica.ClienteAdmin();
    }

    public void Dispose()
    {
        _fabrica.Motor.Restaurar();
        _fabrica.Fila.Restaurar();
    }

    [Fact]
    public async Task Empresa_nova_nasce_com_as_categorias_padrao_e_aceita_outras()
    {
        var empresa = await _admin.CriarEmpresa();
        var rota = $"/empresas/{empresa.Id}/categorias";

        var criada = await _admin.PostAsJsonAsync(rota, new NovaCategoria("  Viagens "));
        var repetida = await _admin.PostAsJsonAsync(rota, new NovaCategoria("salarios"));
        var vazia = await _admin.PostAsJsonAsync(rota, new NovaCategoria(" "));
        var semEmpresa = await _admin.PostAsJsonAsync($"/empresas/{Guid.NewGuid()}/categorias", new NovaCategoria("X"));

        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, vazia.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, semEmpresa.StatusCode);
        var nomes = (await Ler<CategoriaResposta>(rota)).Select(c => c.Nome).ToList();
        Assert.Equal(Categoria.Padrao.Append("Viagens").Order(), nomes.Order());
    }

    [Fact]
    public async Task Regra_vale_na_importacao_sem_ligar_para_acento_e_maiuscula()
    {
        var (empresa, conta) = await EmpresaComConta();
        var tarifas = await IdDaCategoria(empresa, "Tarifas bancárias");
        var outras = await IdDaCategoria(empresa, "Outras");
        await CriarRegra(empresa, "pacote", outras);
        await CriarRegra(empresa, "  Tarifa   Pácote ", tarifas); // mais específica: ganha

        var rota = await Importar(empresa, conta);

        var linha = (await Ler<MovimentoCategorizado>(rota + "/movimentos")).Single(m => m.Descricao == Tarifa);
        Assert.Equal((tarifas, "Tarifas bancárias", "Regra"), (linha.CategoriaId!.Value, linha.Categoria, linha.Origem));
        Assert.Null(linha.Confianca);
    }

    [Fact]
    public async Task Regras_sao_conferidas_e_podem_ser_removidas()
    {
        var (empresa, _) = await EmpresaComConta();
        var (outraEmpresa, _) = await EmpresaComConta();
        var categoria = await IdDaCategoria(empresa, "Impostos");
        var rota = $"/empresas/{empresa}/regras";
        var regra = await CriarRegra(empresa, "IOF", categoria);

        var repetida = await _admin.PostAsJsonAsync(rota, new NovaRegra("iof", categoria));
        var curta = await _admin.PostAsJsonAsync(rota, new NovaRegra(" a ", categoria));
        var alheia = await _admin.PostAsJsonAsync(rota, new NovaRegra("DAS", await IdDaCategoria(outraEmpresa, "Impostos")));

        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, curta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, alheia.StatusCode);
        Assert.Equal(("IOF", "Impostos"), Assert.Single(await Ler<RegraResposta>(rota)) is var r ? (r.Texto, r.Categoria) : default);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"{rota}/{regra.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync($"{rota}/{regra.Id}")).StatusCode);
        Assert.Empty(await Ler<RegraResposta>(rota));
    }

    [Fact]
    public async Task Depois_de_uma_correcao_o_sistema_sugere_sozinho()
    {
        var (empresa, conta) = await EmpresaComConta();
        var tarifas = await IdDaCategoria(empresa, "Tarifas bancárias");
        var primeira = await Importar(empresa, conta);
        Assert.Empty(_fabrica.Motor.PedidosDeCategorias); // sem exemplos, o motor nem é chamado
        var tarifa = (await Ler<MovimentoCategorizado>(primeira + "/movimentos")).Single(m => m.Descricao == Tarifa);

        var correcao = await _admin.PutAsJsonAsync(
            $"{primeira}/movimentos/{tarifa.MovimentoId}/categoria", new CategoriaEscolhida(tarifas));
        Assert.Equal(HttpStatusCode.OK, correcao.StatusCode);

        // O motor falso sugere a categoria do exemplo para as linhas de mesma descrição.
        _fabrica.Motor.Categorizar = pedido => pedido.Linhas
            .Where(l => pedido.Exemplos.Any(e => e.Descricao == l.Descricao))
            .Select(l => new SugestaoDoMotor(l.Id, pedido.Exemplos[0].Categoria, 100m))
            .ToList();
        var segunda = await Importar(empresa, conta);

        var sugerida = (await Ler<MovimentoCategorizado>(segunda + "/movimentos")).Single(m => m.Descricao == Tarifa);
        Assert.Equal((tarifas, "Sugestao", 100m), (sugerida.CategoriaId!.Value, sugerida.Origem, sugerida.Confianca!.Value));
        var exemplo = Assert.Single(_fabrica.Motor.PedidosDeCategorias[^1].Exemplos);
        Assert.Equal((Tarifa, false, tarifas.ToString()), (exemplo.Descricao, exemplo.Entrada, exemplo.Categoria));

        var manual = (await Ler<MovimentoCategorizado>(primeira + "/movimentos")).Single(m => m.Descricao == Tarifa);
        Assert.Equal("Manual", manual.Origem);
        var auditoria = await Ler<AuditoriaLinha>($"/auditoria?empresa={empresa}&acao={AcoesDeAuditoria.CategoriaCorrigida}");
        Assert.Equal(tarifa.MovimentoId, Assert.Single(auditoria).EntidadeId);
    }

    [Fact]
    public async Task Escolha_manual_ganha_da_regra_e_pode_ser_desfeita()
    {
        var (empresa, conta) = await EmpresaComConta();
        var tarifas = await IdDaCategoria(empresa, "Tarifas bancárias");
        var outras = await IdDaCategoria(empresa, "Outras");
        await CriarRegra(empresa, "TARIFA", tarifas);
        var rota = await Importar(empresa, conta);
        var linha = (await Ler<MovimentoCategorizado>(rota + "/movimentos")).Single(m => m.Descricao == Tarifa);
        var daLinha = $"{rota}/movimentos/{linha.MovimentoId}/categoria";

        await _admin.PutAsJsonAsync(daLinha, new CategoriaEscolhida(tarifas));
        await _admin.PutAsJsonAsync(daLinha, new CategoriaEscolhida(outras));
        var reaplicar = await _admin.PostAsync(rota + "/categorizar", null);

        Assert.Equal(
            new ResultadoDaCategorizacao(0, 0, false),
            await reaplicar.Content.ReadFromJsonAsync<ResultadoDaCategorizacao>(Json.Opcoes));
        Assert.Equal("Outras", (await Linha(rota, Tarifa)).Categoria);

        var desfeita = await _admin.DeleteAsync(daLinha);
        var outraVez = await _admin.DeleteAsync(daLinha); // já não há escolha manual: não muda nada

        Assert.Equal(HttpStatusCode.OK, desfeita.StatusCode);
        Assert.Equal(HttpStatusCode.OK, outraVez.StatusCode);
        Assert.Equal(("Tarifas bancárias", "Regra"), await Linha(rota, Tarifa) is var l ? (l.Categoria, l.Origem) : default);
    }

    [Fact]
    public async Task Motor_fora_do_ar_nao_derruba_a_importacao_e_as_regras_valem()
    {
        var (empresa, conta) = await EmpresaComConta();
        var tarifas = await IdDaCategoria(empresa, "Tarifas bancárias");
        var primeira = await Importar(empresa, conta);
        var linha = await Linha(primeira, "PIX REC JOAO");
        await _admin.PutAsJsonAsync(
            $"{primeira}/movimentos/{linha.MovimentoId}/categoria", new CategoriaEscolhida(tarifas));
        await CriarRegra(empresa, "TARIFA", tarifas);
        _fabrica.Motor.Categorizar = _ => throw new MotorIndisponivelException("fora do ar");

        var segunda = await Importar(empresa, conta);
        var resposta = await _admin.PostAsync(segunda + "/categorizar", null);

        var resultado = await resposta.Content.ReadFromJsonAsync<ResultadoDaCategorizacao>(Json.Opcoes);
        Assert.Equal(new ResultadoDaCategorizacao(1, 0, true), resultado);
        Assert.Equal("Regra", (await Linha(segunda, Tarifa)).Origem);
    }

    [Fact]
    public async Task Sugestao_estranha_do_motor_e_ignorada()
    {
        var (empresa, conta) = await EmpresaComConta();
        var primeira = await Importar(empresa, conta);
        var linha = await Linha(primeira, Tarifa);
        await _admin.PutAsJsonAsync(
            $"{primeira}/movimentos/{linha.MovimentoId}/categoria",
            new CategoriaEscolhida(await IdDaCategoria(empresa, "Outras")));
        var (outraEmpresa, _) = await EmpresaComConta();
        var alheia = await IdDaCategoria(outraEmpresa, "Outras");
        _fabrica.Motor.Categorizar = pedido =>
        [
            new SugestaoDoMotor(Guid.NewGuid().ToString(), pedido.Exemplos[0].Categoria, 90m),
            new SugestaoDoMotor(pedido.Linhas[0].Id, alheia.ToString(), 90m),
            new SugestaoDoMotor(pedido.Linhas[1].Id, "não é um id", 90m),
        ];

        var segunda = await Importar(empresa, conta);

        Assert.All(await Ler<MovimentoCategorizado>(segunda + "/movimentos"), m => Assert.Null(m.CategoriaId));
    }

    [Fact]
    public async Task Importacao_pela_fila_tambem_ganha_categorias()
    {
        var (empresa, conta) = await EmpresaComConta();
        await CriarRegra(empresa, "TARIFA", await IdDaCategoria(empresa, "Tarifas bancárias"));
        _fabrica.Fila.Ligada = true;
        var rota = await Importar(empresa, conta);

        await using (var escopo = _fabrica.Services.CreateAsyncScope())
        {
            var processador = escopo.ServiceProvider.GetRequiredService<ProcessadorDaFila>();
            var importacao = (await _admin.GetFromJsonAsync<ImportacaoResposta>(rota, Json.Opcoes))!;
            await processador.ReceberResultadoAsync(
                importacao.Id,
                FormatoDaFila.Escrever(new ResultadoNaFila("ok", null, MotorFalso.RespostaPadrao())),
                CancellationToken.None);
        }

        Assert.Equal("Regra", (await Linha(rota, Tarifa)).Origem);
    }

    [Fact]
    public async Task Leitor_ve_mas_nao_muda_e_quem_e_de_fora_nao_ve()
    {
        var (empresa, conta) = await EmpresaComConta();
        var categoria = await IdDaCategoria(empresa, "Outras");
        var rota = await Importar(empresa, conta);
        var linha = await Linha(rota, Tarifa);
        var leitor = await _fabrica.NovoUsuarioAsync(Perfis.Leitor, empresa);
        var deFora = await _fabrica.NovoUsuarioAsync(Perfis.Analista);
        var daLinha = $"{rota}/movimentos/{linha.MovimentoId}/categoria";

        Assert.Equal(HttpStatusCode.OK, (await leitor.Cliente.GetAsync(rota + "/movimentos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leitor.Cliente.PutAsJsonAsync(daLinha, new CategoriaEscolhida(categoria))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leitor.Cliente.PostAsJsonAsync($"/empresas/{empresa}/regras", new NovaRegra("IOF", categoria))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await deFora.Cliente.GetAsync(rota + "/movimentos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await deFora.Cliente.GetAsync($"/empresas/{empresa}/categorias")).StatusCode);

        var inexistente = $"/empresas/{empresa}/importacoes/{Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(inexistente + "/movimentos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.PostAsync(inexistente + "/categorizar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _admin.PutAsJsonAsync($"{inexistente}/movimentos/{linha.MovimentoId}/categoria",
                new CategoriaEscolhida(categoria))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _admin.DeleteAsync($"{inexistente}/movimentos/{linha.MovimentoId}/categoria")).StatusCode);
    }

    private async Task<(Guid Empresa, Guid Conta)> EmpresaComConta()
    {
        var empresa = await _admin.CriarEmpresa();
        var conta = await _admin.CriarConta(empresa.Id);
        return (empresa.Id, conta.Id);
    }

    private async Task<string> Importar(Guid empresa, Guid conta)
    {
        var resposta = await _admin.PostAsync(
            $"/empresas/{empresa}/contas/{conta}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        Assert.True(resposta.IsSuccessStatusCode);
        var importacao = (await resposta.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!;
        return $"/empresas/{empresa}/importacoes/{importacao.Id}";
    }

    private async Task<Guid> IdDaCategoria(Guid empresa, string nome) =>
        (await Ler<CategoriaResposta>($"/empresas/{empresa}/categorias")).Single(c => c.Nome == nome).Id;

    private async Task<RegraResposta> CriarRegra(Guid empresa, string texto, Guid categoria)
    {
        var resposta = await _admin.PostAsJsonAsync($"/empresas/{empresa}/regras", new NovaRegra(texto, categoria));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<RegraResposta>(Json.Opcoes))!;
    }

    private async Task<MovimentoCategorizado> Linha(string rota, string descricao) =>
        (await Ler<MovimentoCategorizado>(rota + "/movimentos")).Single(m => m.Descricao == descricao);

    private async Task<List<T>> Ler<T>(string rota) =>
        (await _admin.GetFromJsonAsync<List<T>>(rota, Json.Opcoes))!;
}
