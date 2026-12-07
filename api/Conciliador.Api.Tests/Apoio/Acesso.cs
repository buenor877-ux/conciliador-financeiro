using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;

namespace Conciliador.Api.Tests.Apoio;

/// <summary>Usuário criado para um teste, já com o cliente HTTP logado.</summary>
public sealed record UsuarioDeTeste(Guid Id, string Email, string Senha, string Perfil, HttpClient Cliente);

/// <summary>Atalhos de login e de criação de usuários pela própria API.</summary>
public static class Acesso
{
    public static async Task<HttpResponseMessage> TentarEntrarAsync(this FabricaDaApi fabrica, string email, string senha)
    {
        using var cliente = fabrica.CreateClient();
        return await cliente.PostAsJsonAsync("/auth/login", new PedidoLogin(email, senha));
    }

    public static async Task<string> EntrarAsync(this FabricaDaApi fabrica, string email, string senha)
    {
        var resposta = await fabrica.TentarEntrarAsync(email, senha);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<TokenResposta>(Json.Opcoes))!.Token;
    }

    /// <summary>Cria um usuário com o perfil pedido, dá acesso às empresas informadas e já faz o login.</summary>
    public static async Task<UsuarioDeTeste> NovoUsuarioAsync(
        this FabricaDaApi fabrica, string perfil, params Guid[] empresas)
    {
        var admin = fabrica.ClienteAdmin();
        var email = $"{perfil.ToLowerInvariant()}-{Guid.NewGuid():N}@teste.local";
        var senha = DadosDeTeste.SenhaForte();

        var criacao = await admin.PostAsJsonAsync("/usuarios", new NovoUsuario($"Pessoa {perfil}", email, senha, perfil));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var usuario = (await criacao.Content.ReadFromJsonAsync<UsuarioResposta>(Json.Opcoes))!;

        foreach (var empresa in empresas)
        {
            var vinculo = await admin.PutAsync($"/usuarios/{usuario.Id}/empresas/{empresa}", null);
            Assert.Equal(HttpStatusCode.NoContent, vinculo.StatusCode);
        }

        var token = await fabrica.EntrarAsync(email, senha);
        return new UsuarioDeTeste(usuario.Id, email, senha, perfil, fabrica.ClienteCom(token));
    }
}
