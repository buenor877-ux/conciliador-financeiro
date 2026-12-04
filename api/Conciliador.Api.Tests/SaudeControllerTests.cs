using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Conciliador.Api.Tests;

/// <summary>
/// Teste de integração: sobe a API inteira em memória e faz uma requisição HTTP de verdade.
/// </summary>
public class SaudeControllerTests(WebApplicationFactory<Program> fabrica)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _cliente = fabrica.CreateClient();

    [Fact]
    public async Task Saude_responde_ok()
    {
        var resposta = await _cliente.GetAsync("/saude");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadFromJsonAsync<RespostaSaude>();
        Assert.Equal(new RespostaSaude("ok", "api"), corpo);
    }
}
