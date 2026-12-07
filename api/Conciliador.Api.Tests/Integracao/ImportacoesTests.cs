using System.Net;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Motor;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// Fluxo completo de importação, com banco real e motor falso.
/// Os testes que mexem no comportamento do motor falso ficam nesta classe,
/// e o xUnit roda os testes de uma mesma coleção um de cada vez.
/// </summary>
[Collection("api")]
public sealed class ImportacoesTests : IDisposable
{
    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _cliente;

    public ImportacoesTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _cliente = fabrica.ClienteAdmin();
    }

    public void Dispose() => _fabrica.Motor.Restaurar();

    private async Task<(Guid Empresa, Guid Conta)> EmpresaComConta()
    {
        var empresa = await _cliente.CriarEmpresa();
        var conta = await _cliente.CriarConta(empresa.Id);
        return (empresa.Id, conta.Id);
    }

    [Fact]
    public async Task Importa_grava_tudo_e_devolve_o_resumo()
    {
        var (empresa, conta) = await EmpresaComConta();

        var resposta = await _cliente.PostAsync(
            $"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var importacao = (await resposta.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!;
        Assert.Equal(new ResumoResposta(3, 3, 1, 1, 1, 1, 2, 0.6667m), importacao.Resumo);
        Assert.Equal("extrato.ofx", importacao.ArquivoExtrato);
        Assert.Equal(3, importacao.DiasTolerancia);
        Assert.Equal(resposta.Headers.Location!.AbsolutePath, $"/empresas/{empresa}/importacoes/{importacao.Id}");

        // No banco: valores exatos em decimal, sem erro de centavo (RNF01).
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<ConciliadorDbContext>();
        var movimentos = await banco.Movimentos.Where(m => m.ImportacaoId == importacao.Id).ToListAsync();
        Assert.Equal(3, movimentos.Count);
        Assert.Contains(movimentos, m => m.IdExterno == "E2" && m.Valor == -1993.14m);
        Assert.All(movimentos, m => Assert.Equal(empresa, m.EmpresaId));
        Assert.Equal(3, await banco.Lancamentos.CountAsync(l => l.ImportacaoId == importacao.Id));
    }

    [Fact]
    public async Task Consultas_de_conciliacoes_pendencias_e_alertas()
    {
        var (empresa, conta) = await EmpresaComConta();
        var criada = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());
        var id = (await criada.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!.Id;
        var url = $"/empresas/{empresa}/importacoes/{id}";

        var resumo = await _cliente.GetFromJsonAsync<ImportacaoResposta>(url, Json.Opcoes);
        var lista = await _cliente.GetFromJsonAsync<List<ImportacaoResposta>>($"/empresas/{empresa}/importacoes", Json.Opcoes);
        var pares = await _cliente.GetFromJsonAsync<List<ConciliacaoLinha>>($"{url}/conciliacoes", Json.Opcoes);
        var pendencias = await _cliente.GetFromJsonAsync<List<PendenciaLinha>>($"{url}/pendencias", Json.Opcoes);
        var alertas = (await _cliente.GetFromJsonAsync<List<AlertaResposta>>($"{url}/alertas", Json.Opcoes))!;

        Assert.Equal(id, resumo!.Id);
        Assert.Equal([id], lista!.Select(i => i.Id));

        Assert.Equal(2, pares!.Count);
        var exato = pares.Single(p => p.Nivel == "Exato");
        Assert.Equal(("Conciliada", 1500.00m, "PIX REC JOAO", "Recebimento João"),
            (exato.Situacao, exato.Valor, exato.DescricaoExtrato, exato.DescricaoLancamento));
        var provavel = pares.Single(p => p.Nivel == "Provavel");
        Assert.Equal(("Sugerida", 87.5m), (provavel.Situacao, provavel.Similaridade));
        Assert.Equal(new DateOnly(2026, 11, 6), provavel.DataExtrato);
        Assert.Equal(new DateOnly(2026, 11, 5), provavel.DataLancamento);

        Assert.Equal(
            [("extrato", "E3", -49.90m), ("lancamentos", "L3", 800.00m)],
            pendencias!.Select(p => (p.Origem, p.IdExterno, p.Valor)));

        Assert.Equal([TipoAlerta.SemLancamento, TipoAlerta.SemMovimento], alertas.Select(a => a.Tipo).Order());
        Assert.NotNull(alertas.Single(a => a.Tipo == TipoAlerta.SemLancamento).MovimentoId);
        Assert.NotNull(alertas.Single(a => a.Tipo == TipoAlerta.SemMovimento).LancamentoId);
    }

    [Fact]
    public async Task Mesmo_extrato_na_mesma_conta_responde_409_sem_chamar_o_motor()
    {
        var (empresa, conta) = await EmpresaComConta();
        var url = $"/empresas/{empresa}/contas/{conta}/importacoes";
        var primeira = await _cliente.PostAsync(url, DadosDeTeste.Formulario(conteudoExtrato: "extrato unico"));
        var chamadas = _fabrica.Motor.Chamadas;

        // mesmo conteúdo com outro nome de arquivo: continua sendo o mesmo extrato
        var segunda = await _cliente.PostAsync(
            url, DadosDeTeste.Formulario(nomeExtrato: "copia.ofx", conteudoExtrato: "extrato unico"));

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal(chamadas, _fabrica.Motor.Chamadas);
    }

    [Theory]
    [InlineData("", "lancamentos.csv", "Extrato")]
    [InlineData("extrato.pdf", "lancamentos.csv", "Extrato")]
    [InlineData("extrato.ofx", "", "Lancamentos")]
    [InlineData("extrato.ofx", "lancamentos.ofx", "Lancamentos")]
    public async Task Arquivos_faltando_ou_com_extensao_errada_respondem_400(
        string nomeExtrato, string nomeLancamentos, string campo)
    {
        var (empresa, conta) = await EmpresaComConta();

        var resposta = await _cliente.PostAsync(
            $"/empresas/{empresa}/contas/{conta}/importacoes",
            DadosDeTeste.Formulario(nomeExtrato: nomeExtrato, nomeLancamentos: nomeLancamentos));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(campo, problema!.Errors.Keys);
    }

    [Fact]
    public async Task Parametros_fora_da_faixa_respondem_400()
    {
        var (empresa, conta) = await EmpresaComConta();
        var formulario = DadosDeTeste.Formulario();
        formulario.Add(new StringContent("16"), "DiasTolerancia");
        formulario.Add(new StringContent("101"), "SimilaridadeMinima");

        var resposta = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", formulario);

        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["DiasTolerancia", "SimilaridadeMinima"], problema!.Errors.Keys.Order());
    }

    [Fact]
    public async Task Conta_de_outra_empresa_responde_404()
    {
        var (_, conta) = await EmpresaComConta();
        var outra = await _cliente.CriarEmpresa();

        var resposta = await _cliente.PostAsync($"/empresas/{outra.Id}/contas/{conta}/importacoes", DadosDeTeste.Formulario());
        var importacao = await _cliente.GetAsync($"/empresas/{outra.Id}/importacoes/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, importacao.StatusCode);
        foreach (var rota in new[] { "conciliacoes", "pendencias", "alertas" })
        {
            var resp = await _cliente.GetAsync($"/empresas/{outra.Id}/importacoes/{Guid.NewGuid()}/{rota}");
            Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        }
    }

    [Fact]
    public async Task Arquivo_recusado_pelo_motor_responde_422_e_nada_e_gravado()
    {
        var (empresa, conta) = await EmpresaComConta();
        _fabrica.Motor.Falhar(new ArquivoRecusadoException("Nenhuma transação (<STMTTRN>) encontrada no OFX."));

        var resposta = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("STMTTRN", problema!.Detail);
        var lista = await _cliente.GetFromJsonAsync<List<ImportacaoResposta>>($"/empresas/{empresa}/importacoes", Json.Opcoes);
        Assert.Empty(lista!);
    }

    [Fact]
    public async Task Motor_fora_do_ar_responde_503()
    {
        var (empresa, conta) = await EmpresaComConta();
        _fabrica.Motor.Falhar(new MotorIndisponivelException("Não foi possível falar com o motor."));

        var resposta = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
    }

    [Fact]
    public async Task Resposta_do_motor_que_cita_linha_inexistente_responde_503()
    {
        var (empresa, conta) = await EmpresaComConta();
        var padrao = MotorFalso.RespostaPadrao();
        _fabrica.Motor.Responder(padrao with { Pares = [new ParMotor("exato", "E99", "L1", 100m)] });

        var resposta = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
    }

    [Theory]
    [InlineData("duplicidade", TipoAlerta.Duplicidade)]
    [InlineData("valor_divergente", TipoAlerta.ValorDivergente)]
    public async Task Grava_os_outros_tipos_de_alerta(string tipo, TipoAlerta esperado)
    {
        var (empresa, conta) = await EmpresaComConta();
        var padrao = MotorFalso.RespostaPadrao();
        var alerta = new AlertaMotor(tipo, "x", "E3", null, new DateOnly(2026, 11, 5), -49.90m, -45.00m, "TARIFA");
        _fabrica.Motor.Responder(padrao with { Alertas = [alerta] });

        var criada = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());
        var id = (await criada.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!.Id;
        var alertas = await _cliente.GetFromJsonAsync<List<AlertaResposta>>(
            $"/empresas/{empresa}/importacoes/{id}/alertas", Json.Opcoes);

        var unico = Assert.Single(alertas!);
        Assert.Equal((esperado, -45.00m), (unico.Tipo, unico.ValorLancamento));
    }

    [Fact]
    public async Task Tipo_de_alerta_desconhecido_responde_503()
    {
        var (empresa, conta) = await EmpresaComConta();
        var alerta = new AlertaMotor("novo_tipo", "x", null, null, new DateOnly(2026, 11, 5), 1m, null, "x");
        _fabrica.Motor.Responder(MotorFalso.RespostaPadrao() with { Alertas = [alerta] });

        var resposta = await _cliente.PostAsync($"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
    }
}
