using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Controllers;
using Conciliador.Api.Tests.Apoio;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// Teste de integração: sobe a API inteira em memória e faz uma requisição HTTP de verdade.
/// </summary>
[Collection("api")]
public class SaudeControllerTests(FabricaDaApi fabrica)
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

    [Fact]
    public async Task Documentacao_scalar_e_openapi_estao_no_ar()
    {
        Assert.Equal(HttpStatusCode.OK, (await _cliente.GetAsync("/scalar")).StatusCode);
        var openapi = await _cliente.GetStringAsync("/openapi/v1.json");
        Assert.Contains("Conciliador Financeiro", openapi);
        Assert.Contains("/empresas/{empresaId}/contas/{contaId}/importacoes", openapi);
        Assert.Contains("\"bearer\"", openapi);
    }
}
