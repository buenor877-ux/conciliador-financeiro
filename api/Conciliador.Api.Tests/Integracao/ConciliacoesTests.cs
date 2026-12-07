using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Tests.Apoio;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// RF08: confirmar ou rejeitar um par provável, desfazer um par e conciliar à mão um pendente.
/// O motor falso devolve: E1×L1 exato, E2×L2 provável, E3 sem lançamento e L3 sem movimento.
/// </summary>
[Collection("api")]
public class ConciliacoesTests : IDisposable
{
    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _admin;

    public ConciliacoesTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _admin = fabrica.ClienteAdmin();
    }

    public void Dispose()
    {
        _fabrica.Motor.Restaurar();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Confirmar_um_provavel_concilia_e_nao_deixa_confirmar_de_novo()
    {
        var cenario = await Preparar();
        var provavel = cenario.Pares.Single(p => p.Nivel == "Provavel");

        var primeira = await cenario.Analista.PostAsync($"{cenario.Rota}/conciliacoes/{provavel.Id}/confirmar", null);
        var segunda = await cenario.Analista.PostAsync($"{cenario.Rota}/conciliacoes/{provavel.Id}/confirmar", null);

        Assert.Equal(HttpStatusCode.NoContent, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        var pares = await Ler<ConciliacaoLinha>(cenario.Rota + "/conciliacoes");
        Assert.All(pares, p => Assert.Equal("Conciliada", p.Situacao));
        await AssertAuditado(cenario.Empresa, AcoesDeAuditoria.ConciliacaoConfirmada, provavel.Id);
    }

    [Fact]
    public async Task Confirmar_todas_confirma_os_provaveis_de_uma_vez()
    {
        var cenario = await Preparar();

        var primeira = await cenario.Analista.PostAsync($"{cenario.Rota}/conciliacoes/confirmar-todas", null);
        var segunda = await cenario.Analista.PostAsync($"{cenario.Rota}/conciliacoes/confirmar-todas", null);
        var inexistente = await cenario.Analista.PostAsync(
            $"/empresas/{cenario.Empresa}/importacoes/{Guid.NewGuid()}/conciliacoes/confirmar-todas", null);

        Assert.Equal(1, (await primeira.Content.ReadFromJsonAsync<ConfirmacaoEmLote>(Json.Opcoes))!.Confirmadas);
        Assert.Equal(0, (await segunda.Content.ReadFromJsonAsync<ConfirmacaoEmLote>(Json.Opcoes))!.Confirmadas);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.All(await Ler<ConciliacaoLinha>(cenario.Rota + "/conciliacoes"), p => Assert.Equal("Conciliada", p.Situacao));
    }

    [Fact]
    public async Task Rejeitar_um_provavel_devolve_as_duas_linhas_aos_pendentes()
    {
        var cenario = await Preparar();
        var provavel = cenario.Pares.Single(p => p.Nivel == "Provavel");

        var resposta = await cenario.Analista.DeleteAsync($"{cenario.Rota}/conciliacoes/{provavel.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var pendencias = await Ler<PendenciaLinha>(cenario.Rota + "/pendencias");
        Assert.Contains(pendencias, p => p.IdExterno == "E2");
        Assert.Contains(pendencias, p => p.IdExterno == "L2");
        Assert.Single(await Ler<ConciliacaoLinha>(cenario.Rota + "/conciliacoes"));
        await AssertAuditado(cenario.Empresa, AcoesDeAuditoria.ConciliacaoDesfeita, provavel.Id);

        var deNovo = await cenario.Analista.DeleteAsync($"{cenario.Rota}/conciliacoes/{provavel.Id}");
        Assert.Equal(HttpStatusCode.NotFound, deNovo.StatusCode);
    }

    [Fact]
    public async Task Conciliar_a_mao_junta_dois_pendentes_e_resolve_os_alertas()
    {
        var cenario = await Preparar();
        var movimento = cenario.Pendencias.Single(p => p.IdExterno == "E3");
        var lancamento = cenario.Pendencias.Single(p => p.IdExterno == "L3");

        var resposta = await cenario.Analista.PostAsJsonAsync(
            $"{cenario.Rota}/conciliacoes", new NovaConciliacaoManual(movimento.Id, lancamento.Id));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var par = (await resposta.Content.ReadFromJsonAsync<ConciliacaoLinha>(Json.Opcoes))!;
        Assert.Equal(("Manual", "Conciliada"), (par.Nivel, par.Situacao));
        Assert.Equal((-49.90m, 800.00m), (par.Valor, par.ValorLancamento));
        Assert.Empty(await Ler<PendenciaLinha>(cenario.Rota + "/pendencias"));
        Assert.All(await Ler<AlertaResposta>(cenario.Rota + "/alertas"), a => Assert.True(a.Resolvido));
        var registro = await AssertAuditado(cenario.Empresa, AcoesDeAuditoria.ConciliacaoManual, par.Id);
        Assert.Equal("diferença de -849.90", registro.Detalhes);
    }

    [Fact]
    public async Task Linha_que_ja_tem_par_nao_entra_em_outro()
    {
        var cenario = await Preparar();
        var exato = cenario.Pares.Single(p => p.Nivel == "Exato");
        var lancamentoLivre = cenario.Pendencias.Single(p => p.IdExterno == "L3");

        var resposta = await cenario.Analista.PostAsJsonAsync(
            $"{cenario.Rota}/conciliacoes", new NovaConciliacaoManual(exato.MovimentoId, lancamentoLivre.Id));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Linha_de_outra_importacao_nao_serve_para_conciliar()
    {
        var cenario = await Preparar();
        var outra = await Preparar(cenario.Empresa);
        var movimentoDaOutra = outra.Pendencias.Single(p => p.IdExterno == "E3");
        var lancamento = cenario.Pendencias.Single(p => p.IdExterno == "L3");

        var resposta = await cenario.Analista.PostAsJsonAsync(
            $"{cenario.Rota}/conciliacoes", new NovaConciliacaoManual(movimentoDaOutra.Id, lancamento.Id));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_escolher_as_linhas_responde_400()
    {
        var cenario = await Preparar();

        var resposta = await cenario.Analista.PostAsJsonAsync(
            $"{cenario.Rota}/conciliacoes", new NovaConciliacaoManual(Guid.Empty, Guid.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Leitor_nao_confirma_nem_desfaz()
    {
        var cenario = await Preparar();
        var leitor = await _fabrica.NovoUsuarioAsync(Perfis.Leitor, cenario.Empresa);
        var provavel = cenario.Pares.Single(p => p.Nivel == "Provavel");

        var confirmar = await leitor.Cliente.PostAsync($"{cenario.Rota}/conciliacoes/{provavel.Id}/confirmar", null);
        var desfazer = await leitor.Cliente.DeleteAsync($"{cenario.Rota}/conciliacoes/{provavel.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, confirmar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, desfazer.StatusCode);
    }

    [Fact]
    public async Task Par_de_outra_importacao_responde_404()
    {
        var cenario = await Preparar();
        var outra = await Preparar(cenario.Empresa);
        var parDaOutra = outra.Pares.Single(p => p.Nivel == "Provavel");

        var resposta = await cenario.Analista.PostAsync($"{cenario.Rota}/conciliacoes/{parDaOutra.Id}/confirmar", null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    private sealed record Cenario(
        Guid Empresa,
        string Rota,
        HttpClient Analista,
        List<ConciliacaoLinha> Pares,
        List<PendenciaLinha> Pendencias);

    /// <summary>Empresa (ou a informada) + conta nova + importação, e um Analista com acesso.</summary>
    private async Task<Cenario> Preparar(Guid? empresaExistente = null)
    {
        var empresa = empresaExistente ?? (await _admin.CriarEmpresa()).Id;
        var conta = await _admin.CriarConta(empresa, numero: $"{Random.Shared.Next(100000, 999999)}-1");
        var envio = await _admin.PostAsync(
            $"/empresas/{empresa}/contas/{conta.Id}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        envio.EnsureSuccessStatusCode();
        var importacao = (await envio.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!;
        var analista = await _fabrica.NovoUsuarioAsync(Perfis.Analista, empresa);

        var rota = $"/empresas/{empresa}/importacoes/{importacao.Id}";
        return new Cenario(
            empresa, rota, analista.Cliente,
            await Ler<ConciliacaoLinha>(rota + "/conciliacoes"),
            await Ler<PendenciaLinha>(rota + "/pendencias"));
    }

    private async Task<List<T>> Ler<T>(string rota) =>
        (await _admin.GetFromJsonAsync<List<T>>(rota, Json.Opcoes))!;

    private async Task<AuditoriaLinha> AssertAuditado(Guid empresa, string acao, Guid entidade)
    {
        var registros = await Ler<AuditoriaLinha>($"/auditoria?empresa={empresa}&acao={acao}");
        return Assert.Single(registros, r => r.EntidadeId == entidade);
    }
}
