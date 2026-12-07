using System.Net;
using System.Text;
using Conciliador.Tela.Cliente;

namespace Conciliador.Tela.Tests;

/// <summary>
/// O cliente da API com respostas montadas à mão. Cobre o que a API de verdade quase nunca devolve:
/// erro sem corpo, corpo que não é JSON e o texto do campo "detail".
/// </summary>
public class ClienteDaApiTests
{
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "Sua sessão acabou. Entre de novo.")]
    [InlineData(HttpStatusCode.Forbidden, "Seu perfil não permite esta ação.")]
    [InlineData(HttpStatusCode.NotFound, "Não encontrado.")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "O motor de conciliação está fora do ar. Tente daqui a pouco.")]
    [InlineData(HttpStatusCode.BadGateway, "Erro 502 na API.")]
    public async Task Erro_sem_corpo_vira_texto_em_portugues(HttpStatusCode status, string esperado)
    {
        var cliente = Cliente(status, null);

        var erro = await Assert.ThrowsAsync<ErroDaApi>(() => cliente.EmpresasAsync());

        Assert.Equal(status, erro.Status);
        Assert.Equal(esperado, erro.ParaMostrar());
    }

    [Fact]
    public async Task Corpo_que_nao_e_json_tambem_vira_texto_em_portugues()
    {
        var cliente = Cliente(HttpStatusCode.ServiceUnavailable, "<html>proxy fora do ar</html>", "text/html");

        var erro = await Assert.ThrowsAsync<ErroDaApi>(() => cliente.EuAsync());

        Assert.StartsWith("O motor de conciliação está fora do ar", erro.Titulo);
    }

    [Fact]
    public async Task Titulo_e_detalhe_aparecem_juntos()
    {
        var cliente = Cliente(
            HttpStatusCode.UnprocessableEntity,
            """{"title":"O motor recusou o arquivo.","detail":"OFX sem transações."}""");

        var erro = await Assert.ThrowsAsync<ErroDaApi>(() => cliente.EmpresaAsync(Guid.NewGuid()));

        Assert.Equal("O motor recusou o arquivo. OFX sem transações.", erro.Titulo);
        Assert.False(erro.SessaoAcabou);
    }

    [Fact]
    public async Task Le_o_usuario_logado_e_manda_o_token()
    {
        var id = Guid.NewGuid();
        var resposta = new RespostaFixa(
            HttpStatusCode.OK,
            $$"""{"id":"{{id}}","nome":"Ana","email":"ana@teste.local","perfil":"Analista","empresas":[]}""");
        var cliente = new ClienteDaApi(
            new HttpClient(resposta) { BaseAddress = new Uri("http://api/") }, new TokenFixo("abc"));

        var eu = await cliente.EuAsync();

        Assert.Equal((id, "Ana", "Analista"), (eu.Id, eu.Nome, eu.Perfil));
        Assert.Empty(eu.Empresas);
        Assert.Equal("Bearer abc", resposta.Autorizacao);
        Assert.Equal("http://api/auth/eu", resposta.Endereco);
    }

    private static ClienteDaApi Cliente(HttpStatusCode status, string? corpo, string tipo = "application/problem+json") =>
        new(new HttpClient(new RespostaFixa(status, corpo, tipo)) { BaseAddress = new Uri("http://api/") }, new TokenFixo(null));

    private sealed record TokenFixo(string? Token) : IFornecedorDeToken;

    /// <summary>Devolve sempre a mesma resposta e anota o que recebeu.</summary>
    private sealed class RespostaFixa(HttpStatusCode status, string? corpo, string tipo = "application/json")
        : HttpMessageHandler
    {
        public string? Autorizacao { get; private set; }
        public string? Endereco { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
        {
            Autorizacao = pedido.Headers.Authorization?.ToString();
            Endereco = pedido.RequestUri?.ToString();
            var resposta = new HttpResponseMessage(status);
            if (corpo is not null)
            {
                resposta.Content = new StringContent(corpo, Encoding.UTF8, tipo);
            }

            return Task.FromResult(resposta);
        }
    }
}
