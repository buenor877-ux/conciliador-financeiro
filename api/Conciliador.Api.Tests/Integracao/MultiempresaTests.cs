using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// Pronto quando do Marco 4: um usuário de uma empresa não consegue ver dados de outra (RNF02).
/// </summary>
[Collection("api")]
public partial class MultiempresaTests(FabricaDaApi fabrica)
{
    private readonly HttpClient _admin = fabrica.ClienteAdmin();

    [Fact]
    public async Task Lista_so_mostra_as_empresas_do_usuario()
    {
        var minha = await _admin.CriarEmpresa();
        var outra = await _admin.CriarEmpresa();
        var analista = await fabrica.NovoUsuarioAsync(Perfis.Analista, minha.Id);

        var lista = await analista.Cliente.GetFromJsonAsync<List<EmpresaResposta>>("/empresas", Json.Opcoes);
        var eu = await analista.Cliente.GetFromJsonAsync<EuResposta>("/auth/eu", Json.Opcoes);

        Assert.Equal(new[] { minha.Id }, lista!.Select(e => e.Id));
        Assert.Equal(new[] { minha.Id }, eu!.Empresas.Select(e => e.Id));
        Assert.DoesNotContain(lista!, e => e.Id == outra.Id);
    }

    [Fact]
    public async Task Usuario_de_uma_empresa_nao_ve_nem_grava_dados_de_outra()
    {
        var alheia = await PrepararEmpresaComImportacao();
        var minha = await _admin.CriarEmpresa();
        var intruso = await fabrica.NovoUsuarioAsync(Perfis.Analista, minha.Id);
        var chamadasAoMotor = fabrica.Motor.Chamadas;

        string[] leituras =
        [
            $"/empresas/{alheia.Empresa}",
            $"/empresas/{alheia.Empresa}/contas",
            $"/empresas/{alheia.Empresa}/importacoes",
            $"/empresas/{alheia.Empresa}/importacoes/{alheia.Importacao}",
            $"/empresas/{alheia.Empresa}/importacoes/{alheia.Importacao}/conciliacoes",
            $"/empresas/{alheia.Empresa}/importacoes/{alheia.Importacao}/pendencias",
            $"/empresas/{alheia.Empresa}/importacoes/{alheia.Importacao}/alertas",
        ];
        foreach (var rota in leituras)
        {
            await AssertEmpresaEscondida(await intruso.Cliente.GetAsync(rota), rota);
        }

        var conta = await intruso.Cliente.PostAsJsonAsync(
            $"/empresas/{alheia.Empresa}/contas", new NovaConta("001", "99", "99", "invasora"));
        var importacao = await intruso.Cliente.PostAsync(
            $"/empresas/{alheia.Empresa}/contas/{alheia.Conta}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        await AssertEmpresaEscondida(conta, "POST contas");
        await AssertEmpresaEscondida(importacao, "POST importacoes");

        // Nada foi gravado na empresa alheia e o motor nem foi chamado.
        var contas = await _admin.GetFromJsonAsync<List<ContaResposta>>($"/empresas/{alheia.Empresa}/contas", Json.Opcoes);
        Assert.Single(contas!);
        Assert.Equal(chamadasAoMotor, fabrica.Motor.Chamadas);
    }

    /// <summary>
    /// Teste de arquitetura: percorre TODAS as rotas da API que têm {empresaId}.
    /// Se alguém criar um endpoint novo amanhã, ele entra aqui sozinho.
    /// Quem é de fora recebe 404 (filtro de empresa) ou 403 (perfil); quem é de dentro lê normalmente.
    /// </summary>
    [Fact]
    public async Task Todas_as_rotas_com_empresaId_estao_protegidas()
    {
        var alheia = await PrepararEmpresaComImportacao();
        var minha = await _admin.CriarEmpresa();
        var intruso = await fabrica.NovoUsuarioAsync(Perfis.Analista, minha.Id);
        var dono = await fabrica.NovoUsuarioAsync(Perfis.Leitor, alheia.Empresa);

        var valores = new Dictionary<string, Guid>
        {
            ["empresaId"] = alheia.Empresa,
            ["contaId"] = alheia.Conta,
            ["id"] = alheia.Importacao,
            ["conciliacaoId"] = alheia.Par,
            ["movimentoId"] = Guid.NewGuid(),
            ["regraId"] = Guid.NewGuid(),
            ["alertaId"] = Guid.NewGuid(),
            ["usuarioId"] = intruso.Id,
        };
        var rotas = RotasComEmpresa();
        Assert.True(rotas.Count >= 14, $"Esperava pelo menos 14 rotas com {{empresaId}}, achei {rotas.Count}.");

        foreach (var (metodo, modelo) in rotas)
        {
            var url = "/" + Parametro().Replace(modelo, m => valores[m.Groups[1].Value].ToString());
            var resposta = await intruso.Cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), url)
            {
                // O corpo não importa: o filtro de empresa barra antes de ler o pedido.
                Content = metodo == "GET" ? null : DadosDeTeste.Formulario(),
            });

            Assert.True(
                resposta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                $"{metodo} {modelo} respondeu {(int)resposta.StatusCode} para quem é de fora.");
            if (resposta.StatusCode == HttpStatusCode.NotFound)
            {
                await AssertEmpresaEscondida(resposta, $"{metodo} {modelo}");
            }

            // Controle: com os mesmos ids, quem é da empresa consegue ler. Prova que os ids são reais.
            if (metodo == "GET")
            {
                var doDono = await dono.Cliente.GetAsync(url);
                Assert.True(doDono.StatusCode == HttpStatusCode.OK, $"GET {modelo} deveria abrir para o dono.");
            }
        }
    }

    [Fact]
    public async Task Tirar_o_acesso_corta_na_hora_mesmo_com_o_token_valido()
    {
        var empresa = await _admin.CriarEmpresa();
        var leitor = await fabrica.NovoUsuarioAsync(Perfis.Leitor, empresa.Id);
        Assert.Equal(HttpStatusCode.OK, (await leitor.Cliente.GetAsync($"/empresas/{empresa.Id}")).StatusCode);

        var remocao = await _admin.DeleteAsync($"/usuarios/{leitor.Id}/empresas/{empresa.Id}");

        Assert.Equal(HttpStatusCode.NoContent, remocao.StatusCode);
        await AssertEmpresaEscondida(await leitor.Cliente.GetAsync($"/empresas/{empresa.Id}"), "depois de remover");
    }

    private sealed record EmpresaComDados(Guid Empresa, Guid Conta, Guid Importacao, Guid Par);

    private async Task<EmpresaComDados> PrepararEmpresaComImportacao()
    {
        var empresa = await _admin.CriarEmpresa();
        var conta = await _admin.CriarConta(empresa.Id);
        var resposta = await _admin.PostAsync(
            $"/empresas/{empresa.Id}/contas/{conta.Id}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        resposta.EnsureSuccessStatusCode();
        var importacao = (await resposta.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!;
        var pares = await _admin.GetFromJsonAsync<List<ConciliacaoLinha>>(
            $"/empresas/{empresa.Id}/importacoes/{importacao.Id}/conciliacoes", Json.Opcoes);
        return new EmpresaComDados(empresa.Id, conta.Id, importacao.Id, pares![0].Id);
    }

    private List<(string Metodo, string Modelo)> RotasComEmpresa() =>
        fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.Parameters.Any(p => p.Name == "empresaId"))
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(m => (m, e.RoutePattern.RawText!.TrimStart('/'))))
            .ToList();

    private static async Task AssertEmpresaEscondida(HttpResponseMessage resposta, string rota)
    {
        Assert.True(resposta.StatusCode == HttpStatusCode.NotFound, $"{rota} respondeu {(int)resposta.StatusCode}.");
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Empresa não encontrada.", problema!.Title);
    }

    [GeneratedRegex(@"\{(\w+)(:[^}]*)?\}")]
    private static partial Regex Parametro();
}
