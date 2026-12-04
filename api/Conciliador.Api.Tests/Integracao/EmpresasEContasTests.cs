using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;

namespace Conciliador.Api.Tests.Integracao;

[Collection("api")]
public class EmpresasEContasTests(FabricaDaApi fabrica)
{
    private readonly HttpClient _cliente = fabrica.CreateClient();

    [Fact]
    public async Task Cria_empresa_com_cnpj_formatado_e_guarda_so_os_digitos()
    {
        var cnpj = DadosDeTeste.NovoCnpj();
        var formatado = $"{cnpj[..2]}.{cnpj[2..5]}.{cnpj[5..8]}/{cnpj[8..12]}-{cnpj[12..]}";

        var resposta = await _cliente.PostAsJsonAsync("/empresas", new NovaEmpresa("  Padaria Aurora  ", formatado));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var empresa = await resposta.Content.ReadFromJsonAsync<EmpresaResposta>();
        Assert.Equal("Padaria Aurora", empresa!.Nome);
        Assert.Equal(cnpj, empresa.Cnpj);
        Assert.Equal($"/empresas/{empresa.Id}", resposta.Headers.Location!.AbsolutePath);

        var lida = await _cliente.GetFromJsonAsync<EmpresaResposta>($"/empresas/{empresa.Id}");
        Assert.Equal(empresa, lida);
        var todas = await _cliente.GetFromJsonAsync<List<EmpresaResposta>>("/empresas");
        Assert.Contains(todas!, e => e.Id == empresa.Id);
    }

    [Fact]
    public async Task Cnpj_repetido_responde_409()
    {
        var empresa = await _cliente.CriarEmpresa();

        var resposta = await _cliente.PostAsJsonAsync("/empresas", new NovaEmpresa("Outra", empresa.Cnpj));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Theory]
    [InlineData("", "11222333000181", "Nome")]
    [InlineData("Empresa", "11222333000182", "Cnpj")]
    [InlineData("Empresa", "11111111111111", "Cnpj")]
    public async Task Dados_invalidos_respondem_400_com_o_campo_errado(string nome, string cnpj, string campo)
    {
        var resposta = await _cliente.PostAsJsonAsync("/empresas", new NovaEmpresa(nome, cnpj));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(campo, problema!.Errors.Keys);
    }

    [Fact]
    public async Task Empresa_inexistente_responde_404()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync($"/empresas/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync($"/empresas/{id}/contas")).StatusCode);
        var conta = new NovaConta("001", "1234", "1", null);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await _cliente.PostAsJsonAsync($"/empresas/{id}/contas", conta)).StatusCode);
    }

    [Fact]
    public async Task Cria_e_lista_contas_da_empresa()
    {
        var empresa = await _cliente.CriarEmpresa();

        var conta = await _cliente.CriarConta(empresa.Id);
        var repetida = await _cliente.PostAsJsonAsync(
            $"/empresas/{empresa.Id}/contas", new NovaConta("341", "1234", "56789-0", null));
        var contas = await _cliente.GetFromJsonAsync<List<ContaResposta>>($"/empresas/{empresa.Id}/contas");

        Assert.Equal("341", conta.Banco);
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        Assert.Equal([conta.Id], contas!.Select(c => c.Id));
    }

    [Theory]
    [InlineData("41", "1234", "1-2", "Banco")]
    [InlineData("341", "12a4", "1-2", "Agencia")]
    [InlineData("341", "1234", "", "Numero")]
    public async Task Conta_invalida_responde_400(string banco, string agencia, string numero, string campo)
    {
        var empresa = await _cliente.CriarEmpresa();

        var resposta = await _cliente.PostAsJsonAsync(
            $"/empresas/{empresa.Id}/contas", new NovaConta(banco, agencia, numero, null));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(campo, problema!.Errors.Keys);
    }
}
