using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>Login, token JWT e bloqueio por tentativas erradas.</summary>
[Collection("api")]
public class AutenticacaoTests(FabricaDaApi fabrica)
{
    [Fact]
    public async Task Login_certo_devolve_token_que_abre_as_rotas()
    {
        var resposta = await fabrica.TentarEntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var token = (await resposta.Content.ReadFromJsonAsync<TokenResposta>(Json.Opcoes))!;
        Assert.Equal(Perfis.Administrador, token.Perfil);
        Assert.InRange(token.ExpiraEm, DateTimeOffset.UtcNow.AddMinutes(58), DateTimeOffset.UtcNow.AddMinutes(61));

        var eu = await fabrica.ClienteCom(token.Token).GetFromJsonAsync<EuResposta>("/auth/eu", Json.Opcoes);
        Assert.Equal(FabricaDaApi.EmailAdmin, eu!.Email);
        Assert.Equal(Perfis.Administrador, eu.Perfil);
    }

    [Theory]
    [InlineData("/empresas")]
    [InlineData("/auth/eu")]
    [InlineData("/usuarios")]
    [InlineData("/auditoria")]
    public async Task Sem_token_responde_401(string rota)
    {
        var resposta = await fabrica.CreateClient().GetAsync(rota);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Senha_errada_e_email_inexistente_dao_a_mesma_resposta()
    {
        var senhaErrada = await fabrica.TentarEntrarAsync(FabricaDaApi.EmailAdmin, DadosDeTeste.SenhaForte());
        var emailInexistente = await fabrica.TentarEntrarAsync("ninguem@teste.local", DadosDeTeste.SenhaForte());

        Assert.Equal(HttpStatusCode.Unauthorized, senhaErrada.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, emailInexistente.StatusCode);
        var titulo1 = (await senhaErrada.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;
        var titulo2 = (await emailInexistente.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;
        Assert.Equal(titulo1, titulo2);

        // O administrador continua entrando: uma senha errada não bloqueia.
        await fabrica.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin);
    }

    [Fact]
    public async Task Cinco_senhas_erradas_bloqueiam_a_conta_mesmo_com_a_senha_certa_depois()
    {
        var leitor = await fabrica.NovoUsuarioAsync(Perfis.Leitor);

        for (var tentativa = 1; tentativa <= 5; tentativa++)
        {
            var errada = await fabrica.TentarEntrarAsync(leitor.Email, DadosDeTeste.SenhaForte());
            Assert.Equal(HttpStatusCode.Unauthorized, errada.StatusCode);
        }

        var certa = await fabrica.TentarEntrarAsync(leitor.Email, leitor.Senha);
        Assert.Equal(HttpStatusCode.Unauthorized, certa.StatusCode);
    }

    [Fact]
    public async Task Token_vencido_e_recusado()
    {
        var duasHorasAtras = new RelogioParado(DateTimeOffset.UtcNow.AddHours(-2));
        var token = Gerar(fabrica.ChaveJwt, duasHorasAtras, Perfis.Administrador);

        var resposta = await fabrica.ClienteCom(token).GetAsync("/empresas");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Token_assinado_com_outra_chave_e_recusado()
    {
        var chaveDoAtacante = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "-chave-de-outra-pessoa";
        var token = Gerar(chaveDoAtacante, TimeProvider.System, Perfis.Administrador);

        var resposta = await fabrica.ClienteCom(token).GetAsync("/empresas");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Trocar_o_perfil_dentro_do_token_invalida_a_assinatura()
    {
        var leitor = await fabrica.NovoUsuarioAsync(Perfis.Leitor);
        var token = leitor.Cliente.DefaultRequestHeaders.Authorization!.Parameter!;
        var partes = token.Split('.');
        var conteudo = JsonNode.Parse(Base64UrlEncoder.Decode(partes[1]))!;
        conteudo["role"] = Perfis.Administrador;
        var adulterado = $"{partes[0]}.{Base64UrlEncoder.Encode(conteudo.ToJsonString())}.{partes[2]}";

        var resposta = await fabrica.ClienteCom(adulterado).GetAsync("/usuarios");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Token_sem_assinatura_alg_none_e_recusado()
    {
        var cabecalho = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var conteudo = Base64UrlEncoder.Encode(
            $$"""{"sub":"{{Guid.NewGuid()}}","role":"Administrador","iss":"conciliador-api","aud":"conciliador","nbf":{{agora}},"exp":{{agora + 600}}}""");

        var resposta = await fabrica.ClienteCom($"{cabecalho}.{conteudo}.").GetAsync("/empresas");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    private static string Gerar(string chave, TimeProvider relogio, string perfil)
    {
        var gerador = new GeradorDeToken(Options.Create(new OpcoesJwt { Chave = chave }), relogio);
        var usuario = new Usuario { Nome = "Falso", Email = "falso@teste.local" };
        return gerador.Gerar(usuario, perfil).Token;
    }
}

/// <summary>Relógio parado num instante escolhido, para fabricar tokens do passado.</summary>
public sealed class RelogioParado(DateTimeOffset agora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => agora;
}
