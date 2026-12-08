using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Motor;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Tests.Apoio;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// RF17, o assistente com IA. Quem esconde os dados é o motor (testado em Python);
/// aqui se confere quem pode perguntar, o que a API manda ao motor e a auditoria.
/// </summary>
[Collection("api")]
public sealed class AssistenteTests : IDisposable
{
    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _admin;

    public AssistenteTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _admin = fabrica.ClienteAdmin();
    }

    public void Dispose() => _fabrica.Motor.Restaurar();

    [Fact]
    public async Task Explica_o_alerta_e_registra_na_auditoria()
    {
        var (empresa, endereco, alerta) = await AlertaImportado(TipoAlerta.SemMovimento);

        var resposta = await _admin.PostAsync(endereco, null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var explicacao = await resposta.Content.ReadFromJsonAsync<ExplicacaoResposta>(Json.Opcoes);
        Assert.Equal("Confira a tarifa no banco.", explicacao!.Explicacao);
        Assert.Equal(
            new PedidoDeExplicacao("sem_movimento", new DateOnly(2026, 11, 5), 800.00m, null, "Recebimento cliente Ana"),
            Assert.Single(_fabrica.Motor.PedidosDeExplicacao));
        var registros = await _admin.GetFromJsonAsync<List<AuditoriaLinha>>(
            $"/auditoria?empresa={empresa}&acao={AcoesDeAuditoria.AssistenteConsultado}", Json.Opcoes);
        Assert.Equal(alerta, Assert.Single(registros!).EntidadeId);
    }

    [Fact]
    public async Task Leitor_nao_pode_e_quem_e_de_fora_nao_ve()
    {
        var (empresa, endereco, _) = await AlertaImportado(TipoAlerta.SemLancamento);
        var leitor = await _fabrica.NovoUsuarioAsync(Perfis.Leitor, empresa);
        var deFora = await _fabrica.NovoUsuarioAsync(Perfis.Analista);

        Assert.Equal(HttpStatusCode.Forbidden, (await leitor.Cliente.PostAsync(endereco, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await deFora.Cliente.PostAsync(endereco, null)).StatusCode);
        Assert.Empty(_fabrica.Motor.PedidosDeExplicacao);
    }

    [Fact]
    public async Task Alerta_que_nao_existe_responde_404()
    {
        var (_, endereco, alerta) = await AlertaImportado(TipoAlerta.SemLancamento);

        var resposta = await _admin.PostAsync(endereco.Replace(alerta.ToString(), Guid.NewGuid().ToString()), null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Assistente_indisponivel_responde_503_com_o_motivo()
    {
        var (_, endereco, _) = await AlertaImportado(TipoAlerta.SemLancamento);
        _fabrica.Motor.Falhar(new AssistenteIndisponivelException("Falta a chave."));

        var resposta = await _admin.PostAsync(endereco, null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.Contains("Falta a chave.", await resposta.Content.ReadAsStringAsync());
    }

    private async Task<(Guid Empresa, string Endereco, Guid Alerta)> AlertaImportado(TipoAlerta tipo)
    {
        var empresa = await _admin.CriarEmpresa();
        var conta = await _admin.CriarConta(empresa.Id);
        var envio = await _admin.PostAsync(
            $"/empresas/{empresa.Id}/contas/{conta.Id}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        var importacao = (await envio.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!;
        var alertas = await _admin.GetFromJsonAsync<List<AlertaResposta>>(
            $"/empresas/{empresa.Id}/importacoes/{importacao.Id}/alertas", Json.Opcoes);
        var alerta = alertas!.Single(a => a.Tipo == tipo).Id;
        return (empresa.Id,
            $"/empresas/{empresa.Id}/importacoes/{importacao.Id}/alertas/{alerta}/explicacao",
            alerta);
    }
}
