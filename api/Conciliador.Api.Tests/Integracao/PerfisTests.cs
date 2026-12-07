using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>O que cada perfil pode e não pode fazer (RF13).</summary>
[Collection("api")]
public class PerfisTests(FabricaDaApi fabrica)
{
    private readonly HttpClient _admin = fabrica.ClienteAdmin();

    [Fact]
    public async Task Leitor_so_consulta()
    {
        var empresa = await _admin.CriarEmpresa();
        var conta = await _admin.CriarConta(empresa.Id);
        var leitor = await fabrica.NovoUsuarioAsync(Perfis.Leitor, empresa.Id);

        Assert.Equal(HttpStatusCode.OK, (await leitor.Cliente.GetAsync($"/empresas/{empresa.Id}/contas")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await leitor.Cliente.GetAsync($"/empresas/{empresa.Id}/importacoes")).StatusCode);

        var novaConta = await leitor.Cliente.PostAsJsonAsync(
            $"/empresas/{empresa.Id}/contas", new NovaConta("001", "1", "2", null));
        var importacao = await leitor.Cliente.PostAsync(
            $"/empresas/{empresa.Id}/contas/{conta.Id}/importacoes", DadosDeTeste.Formulario());
        var novaEmpresa = await leitor.Cliente.PostAsJsonAsync(
            "/empresas", new NovaEmpresa("Leitor Ltda", DadosDeTeste.NovoCnpj()));

        Assert.Equal(HttpStatusCode.Forbidden, novaConta.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, importacao.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, novaEmpresa.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leitor.Cliente.GetAsync("/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leitor.Cliente.GetAsync("/auditoria")).StatusCode);
    }

    [Fact]
    public async Task Analista_trabalha_na_empresa_mas_nao_administra()
    {
        var empresa = await _admin.CriarEmpresa();
        var analista = await fabrica.NovoUsuarioAsync(Perfis.Analista, empresa.Id);

        var conta = await analista.Cliente.PostAsJsonAsync(
            $"/empresas/{empresa.Id}/contas", new NovaConta("237", "4321", "998877-1", null));
        var novaEmpresa = await analista.Cliente.PostAsJsonAsync(
            "/empresas", new NovaEmpresa("Analista Ltda", DadosDeTeste.NovoCnpj()));
        var novoUsuario = await analista.Cliente.PostAsJsonAsync(
            "/usuarios", new NovoUsuario("Outro", "outro@teste.local", DadosDeTeste.SenhaForte(), Perfis.Administrador));

        Assert.Equal(HttpStatusCode.Created, conta.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, novaEmpresa.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, novoUsuario.StatusCode);
    }

    [Theory]
    [InlineData("curta1A")]
    [InlineData("semnumeroAqui")]
    [InlineData("semmaiuscula123")]
    public async Task Senha_fraca_responde_400(string senha)
    {
        var resposta = await _admin.PostAsJsonAsync(
            "/usuarios", new NovoUsuario("Fraca", $"fraca-{Guid.NewGuid():N}@teste.local", senha, Perfis.Leitor));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problema!.Errors.ContainsKey("Senha"));
    }

    [Fact]
    public async Task Email_repetido_responde_409()
    {
        var leitor = await fabrica.NovoUsuarioAsync(Perfis.Leitor);

        var resposta = await _admin.PostAsJsonAsync(
            "/usuarios", new NovoUsuario("Copia", leitor.Email, DadosDeTeste.SenhaForte(), Perfis.Leitor));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Perfil_inexistente_responde_400_e_nao_cria_o_usuario()
    {
        var email = $"chefe-{Guid.NewGuid():N}@teste.local";

        var resposta = await _admin.PostAsJsonAsync(
            "/usuarios", new NovoUsuario("Chefe", email, DadosDeTeste.SenhaForte(), "SuperUsuario"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var todos = await _admin.GetFromJsonAsync<List<UsuarioResposta>>("/usuarios", Json.Opcoes);
        Assert.DoesNotContain(todos!, u => u.Email == email);
    }
}
