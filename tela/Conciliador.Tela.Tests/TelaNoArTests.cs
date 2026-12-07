using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Conciliador.Tela.Tests;

/// <summary>
/// Sobe a tela de verdade (o Program.cs inteiro), sem navegador: saúde, cabeçalhos de proteção,
/// página não encontrada e o script do Blazor (o mesmo que faltou no Docker).
/// </summary>
public class TelaNoArTests(TelaNoArTests.Fabrica fabrica) : IClassFixture<TelaNoArTests.Fabrica>
{
    [Fact]
    public async Task Saude_responde_ok()
    {
        var resposta = await fabrica.CreateClient().GetAsync("/saude");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains("tela", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pagina_inicial_traz_os_cabecalhos_de_protecao_e_o_script_do_blazor()
    {
        var cliente = fabrica.CreateClient();

        var pagina = await cliente.GetAsync("/");
        var script = await cliente.GetAsync("/_framework/blazor.web.js");

        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        Assert.Equal("nosniff", pagina.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", pagina.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", pagina.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("lang=\"pt-BR\"", await pagina.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
    }

    [Fact]
    public async Task Endereco_que_nao_existe_responde_404_em_portugues()
    {
        var resposta = await fabrica.CreateClient().GetAsync("/nao-existe/de-jeito-nenhum");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Contains("lang=\"pt-BR\"", await resposta.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Ambiente "Production", para passar também pelo tratamento de erro e pelo HSTS.
    /// <c>UseStaticWebAssets</c> acha os arquivos do Blazor na pasta do build (no Docker eles vêm do publish).
    /// </summary>
    public sealed class Fabrica : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseEnvironment("Production").UseStaticWebAssets();
    }
}
