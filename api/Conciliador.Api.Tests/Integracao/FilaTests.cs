using System.Net;
using System.Net.Http.Json;
using System.Text;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>Regras da importação pela fila (RF15), com banco real e fila falsa.</summary>
[Collection("api")]
public sealed class FilaTests : IDisposable
{
    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _cliente;

    public FilaTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _fabrica.Fila.Restaurar();
        _fabrica.Fila.Ligada = true;
        _cliente = fabrica.ClienteAdmin();
    }

    public void Dispose() => _fabrica.Fila.Restaurar();

    [Fact]
    public async Task Arquivo_grande_responde_202_na_hora_sem_chamar_o_motor()
    {
        var chamadas = _fabrica.Motor.Chamadas;
        var (envio, importacao, rota) = await Enviar();

        Assert.Equal(HttpStatusCode.Accepted, envio.StatusCode);
        Assert.Equal(EstadoImportacao.NaFila, importacao.Estado);
        Assert.Equal(rota, envio.Headers.Location!.AbsolutePath);
        Assert.Equal(chamadas, _fabrica.Motor.Chamadas);
        var (id, pedido) = Assert.Single(_fabrica.Fila.Publicados);
        Assert.Equal(importacao.Id, id);
        Assert.Equal("extrato.ofx", pedido.Extrato.Nome);
        Assert.Equal(3, pedido.DiasTolerancia);
        Assert.Empty(await Ler<ConciliacaoLinha>(rota + "/conciliacoes"));
    }

    [Fact]
    public async Task Resultado_da_fila_grava_tudo_uma_vez_so()
    {
        var (_, importacao, rota) = await Enviar();
        var corpo = FormatoDaFila.Escrever(new ResultadoNaFila("ok", null, MotorFalso.RespostaPadrao()));

        await Receber(importacao.Id, corpo);
        await Receber(importacao.Id, corpo); // mensagem repetida: ignorada

        var gravada = await Obter(rota);
        Assert.Equal(EstadoImportacao.Concluida, gravada.Estado);
        Assert.Equal(new ResumoResposta(3, 3, 1, 1, 1, 1, 2, 0.6667m), gravada.Resumo);
        Assert.Equal(2, (await Ler<ConciliacaoLinha>(rota + "/conciliacoes")).Count);
        Assert.Equal(2, (await Ler<PendenciaLinha>(rota + "/pendencias")).Count);
        var alertas = await Ler<AlertaResposta>(rota + "/alertas");
        var tarifa = Assert.Single(alertas, x => x.Tipo == TipoAlerta.SemLancamento);
        Assert.NotNull(tarifa.MovimentoId);
        Assert.Null(tarifa.LancamentoId);
        Assert.Null(tarifa.ValorLancamento);
        Assert.Equal((-49.90m, new DateOnly(2026, 11, 5), "TARIFA PACOTE"), (tarifa.Valor, tarifa.Data, tarifa.Descricao));
        Assert.Single(alertas, x => x.Tipo == TipoAlerta.SemMovimento && x.LancamentoId is not null);
        var provavel = Assert.Single(await Ler<ConciliacaoLinha>(rota + "/conciliacoes"), x => x.Nivel == "Provavel");
        Assert.Equal(("Sugerida", 87.5m, -1993.14m), (provavel.Situacao, provavel.Similaridade, provavel.Valor));
    }

    [Fact]
    public async Task Resultado_com_valor_divergente_grava_o_valor_do_lancamento()
    {
        var (_, importacao, rota) = await Enviar();
        var padrao = MotorFalso.RespostaPadrao();
        var divergente = padrao with
        {
            Alertas =
            [
                new AlertaMotor("valor_divergente", "Difere.", "E3", "L3", new DateOnly(2026, 11, 5), -49.90m, -45.00m, "TARIFA"),
            ],
        };

        await Receber(importacao.Id, FormatoDaFila.Escrever(new ResultadoNaFila("ok", null, divergente)));

        var alerta = Assert.Single(await Ler<AlertaResposta>(rota + "/alertas"));
        Assert.Equal(-45.00m, alerta.ValorLancamento);
        Assert.NotNull(alerta.LancamentoId);
    }

    [Fact]
    public async Task Arquivo_recusado_pelo_motor_marca_falha_e_pode_ser_reenviado()
    {
        var conteudo = "OFX " + Guid.NewGuid();
        var (empresa, conta) = await EmpresaComConta();
        var (_, importacao, rota) = await Enviar(empresa, conta, conteudo);

        await Receber(importacao.Id, FormatoDaFila.Escrever(new ResultadoNaFila("erro", "OFX sem transações.", null)));

        var falhou = await Obter(rota);
        Assert.Equal(EstadoImportacao.Falhou, falhou.Estado);
        Assert.Equal("OFX sem transações.", falhou.Erro);
        var (deNovo, _, _) = await Enviar(empresa, conta, conteudo);
        Assert.Equal(HttpStatusCode.Accepted, deNovo.StatusCode);
    }

    [Fact]
    public async Task Resultado_estragado_marca_falha()
    {
        var (_, primeira, rotaDaPrimeira) = await Enviar();
        await Receber(primeira.Id, Encoding.UTF8.GetBytes("isto não é gzip"));

        var (_, segunda, rotaDaSegunda) = await Enviar();
        var semAsLinhas = MotorFalso.RespostaPadrao() with { Movimentos = [] };
        await Receber(segunda.Id, FormatoDaFila.Escrever(new ResultadoNaFila("ok", null, semAsLinhas)));

        Assert.Equal("O motor devolveu um resultado inválido.", (await Obter(rotaDaPrimeira)).Erro);
        Assert.Equal(EstadoImportacao.Falhou, (await Obter(rotaDaSegunda)).Estado);
        Assert.Empty(await Ler<PendenciaLinha>(rotaDaSegunda + "/pendencias"));
    }

    [Fact]
    public async Task Enquanto_esta_na_fila_o_mesmo_extrato_e_recusado()
    {
        var conteudo = "OFX " + Guid.NewGuid();
        var (empresa, conta) = await EmpresaComConta();
        await Enviar(empresa, conta, conteudo);

        var (repetido, _, _) = await Enviar(empresa, conta, conteudo, lerCorpo: false);

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
    }

    [Fact]
    public async Task Fila_fora_do_ar_responde_503_e_nao_prende_o_arquivo()
    {
        var conteudo = "OFX " + Guid.NewGuid();
        var (empresa, conta) = await EmpresaComConta();
        _fabrica.Fila.ForaDoAr = true;

        var (resposta, _, _) = await Enviar(empresa, conta, conteudo, lerCorpo: false);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Json.Opcoes);
        Assert.Equal("Fila de processamento indisponível", problema!.Title);
        var lista = await Ler<ImportacaoResposta>($"/empresas/{empresa}/importacoes");
        Assert.Equal(EstadoImportacao.Falhou, Assert.Single(lista).Estado);

        _fabrica.Fila.ForaDoAr = false;
        var (deNovo, _, _) = await Enviar(empresa, conta, conteudo);
        Assert.Equal(HttpStatusCode.Accepted, deNovo.StatusCode);
    }

    private async Task<(Guid Empresa, Guid Conta)> EmpresaComConta()
    {
        var empresa = await _cliente.CriarEmpresa();
        var conta = await _cliente.CriarConta(empresa.Id);
        return (empresa.Id, conta.Id);
    }

    private async Task<(HttpResponseMessage Resposta, ImportacaoResposta Importacao, string Rota)> Enviar()
    {
        var (empresa, conta) = await EmpresaComConta();
        return await Enviar(empresa, conta, "OFX " + Guid.NewGuid());
    }

    private async Task<(HttpResponseMessage Resposta, ImportacaoResposta Importacao, string Rota)> Enviar(
        Guid empresa, Guid conta, string conteudo, bool lerCorpo = true)
    {
        var resposta = await _cliente.PostAsync(
            $"/empresas/{empresa}/contas/{conta}/importacoes", DadosDeTeste.Formulario(conteudoExtrato: conteudo));
        if (!lerCorpo)
        {
            return (resposta, null!, string.Empty);
        }

        var importacao = (await resposta.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!;
        return (resposta, importacao, $"/empresas/{empresa}/importacoes/{importacao.Id}");
    }

    private async Task Receber(Guid importacaoId, byte[] corpo)
    {
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var processador = escopo.ServiceProvider.GetRequiredService<ProcessadorDaFila>();
        await processador.ReceberResultadoAsync(importacaoId, corpo, CancellationToken.None);
    }

    private async Task<ImportacaoResposta> Obter(string rota) =>
        (await _cliente.GetFromJsonAsync<ImportacaoResposta>(rota, Json.Opcoes))!;

    private async Task<List<T>> Ler<T>(string rota) =>
        (await _cliente.GetFromJsonAsync<List<T>>(rota, Json.Opcoes))!;
}
