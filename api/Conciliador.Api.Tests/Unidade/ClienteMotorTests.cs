using System.Net;
using System.Text;
using Conciliador.Api.Contratos;
using Conciliador.Api.Motor;

namespace Conciliador.Api.Tests.Unidade;

/// <summary>
/// Testa o ClienteMotor sem subir o motor: um "manipulador falso" faz o papel da rede
/// e devolve a resposta que o teste quiser.
/// </summary>
public class ClienteMotorTests
{
    private sealed class RedeFalsa(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? Pedido { get; private set; }
        public string CorpoDoPedido { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
        {
            Pedido = pedido;
            CorpoDoPedido = await pedido.Content!.ReadAsStringAsync(cancelamento);
            return await responder(pedido);
        }
    }

    private static (ClienteMotor Cliente, RedeFalsa Rede) Criar(HttpStatusCode status, string corpo) =>
        Criar(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        }));

    private static (ClienteMotor Cliente, RedeFalsa Rede) Criar(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
    {
        var rede = new RedeFalsa(responder);
        var http = new HttpClient(rede) { BaseAddress = new Uri("http://motor:8000/") };
        return (new ClienteMotor(http), rede);
    }

    private static Task<RespostaMotor> Conciliar(ClienteMotor cliente) => cliente.ConciliarAsync(
        new ArquivoEnviado("extrato.ofx", "OFX"u8.ToArray()),
        new ArquivoEnviado("lancamentos.xlsx", "XLSX"u8.ToArray()),
        new ParametrosConciliacao(2, 75.5m),
        CancellationToken.None);

    private static readonly PedidoDeExplicacao Divergencia =
        new("valor_divergente", new DateOnly(2026, 11, 5), -1234.50m, -1200.00m, "PAGTO LOPES");

    [Fact]
    public async Task Explicar_manda_os_valores_como_texto_e_le_a_resposta()
    {
        var (cliente, rede) = Criar(
            HttpStatusCode.OK,
            """{"explicacao": "Confira.", "enviado_para_ia": "PAGTO [NOME_1]", "etiqueta_alterada": true}""");

        var resposta = await cliente.ExplicarAsync(Divergencia, CancellationToken.None);

        Assert.Equal(new ExplicacaoDoMotor("Confira.", "PAGTO [NOME_1]", true), resposta);
        Assert.Equal("http://motor:8000/explicar", rede.Pedido!.RequestUri!.ToString());
        Assert.Contains("\"valor\":\"-1234.50\"", rede.CorpoDoPedido);
        Assert.Contains("\"valor_lancamento\":\"-1200.00\"", rede.CorpoDoPedido);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Explicar_repassa_o_motivo_quando_o_assistente_falha(HttpStatusCode status)
    {
        var (cliente, _) = Criar(status, """{"detail": "Falta a chave."}""");

        var erro = await Assert.ThrowsAsync<AssistenteIndisponivelException>(
            () => cliente.ExplicarAsync(Divergencia, CancellationToken.None));

        Assert.Equal("Falta a chave.", erro.Message);
    }

    private const string RespostaReal = """
        {
          "resumo": {"movimentos_extrato": 2, "lancamentos": 1, "exatos": 1, "provaveis": 0,
                     "pendentes_extrato": 1, "pendentes_lancamentos": 0, "alertas": 1,
                     "taxa_automatica": 0.5},
          "pares": [{"nivel": "exato", "extrato_id": "AUR1", "lancamento_id": "L1",
                     "data_extrato": "2026-11-02", "data_lancamento": "2026-11-02", "valor": "1174.95",
                     "descricao_extrato": "PIX REC LUAN", "descricao_lancamento": "Luan", "similaridade": 100.0}],
          "alertas": [{"tipo": "valor_divergente", "mensagem": "Valor difere em -0.10.", "extrato_id": "AUR2",
                       "lancamento_id": "L9", "data": "2026-11-09", "valor": "-1993.14",
                       "valor_lancamento": "-1993.04", "descricao": "PIX ENV LOPES"}],
          "movimentos": [{"id": "AUR1", "data": "2026-11-02", "valor": "1174.95", "descricao": "PIX REC LUAN"},
                         {"id": "AUR2", "data": "2026-11-09", "valor": "-1993.14", "descricao": "PIX ENV LOPES"}],
          "lancamentos": [{"id": "L1", "data": "2026-11-02", "valor": "1174.95", "descricao": "Luan"}]
        }
        """;

    [Fact]
    public async Task Le_a_resposta_do_motor_com_valores_exatos()
    {
        var (cliente, _) = Criar(HttpStatusCode.OK, RespostaReal);

        var resposta = await Conciliar(cliente);

        Assert.Equal(0.5m, resposta.Resumo.TaxaAutomatica);
        Assert.Equal(new ParMotor("exato", "AUR1", "L1", 100.0m), resposta.Pares.Single());
        var alerta = resposta.Alertas.Single();
        Assert.Equal((-1993.14m, -1993.04m), (alerta.Valor, alerta.ValorLancamento));
        Assert.Equal(new DateOnly(2026, 11, 9), alerta.Data);
        Assert.Equal(new LinhaMotor("AUR1", new DateOnly(2026, 11, 2), 1174.95m, "PIX REC LUAN"), resposta.Movimentos[0]);
        Assert.Single(resposta.Lancamentos);
    }

    [Fact]
    public async Task Envia_os_arquivos_e_as_regras_no_formato_do_motor()
    {
        var (cliente, rede) = Criar(HttpStatusCode.OK, RespostaReal);

        await Conciliar(cliente);

        Assert.Equal(HttpMethod.Post, rede.Pedido!.Method);
        Assert.Equal("/conciliar?dias_tolerancia=2&similaridade_minima=75.5", rede.Pedido.RequestUri!.PathAndQuery);
        Assert.Contains("name=extrato; filename=extrato.ofx", rede.CorpoDoPedido);
        Assert.Contains("name=lancamentos; filename=lancamentos.xlsx", rede.CorpoDoPedido);
    }

    [Fact]
    public async Task Pede_a_planilha_com_os_valores_em_texto_e_devolve_os_bytes()
    {
        var (cliente, rede) = Criar(HttpStatusCode.OK, "planilha");
        var fechamento = new Fechamento(
            "Empresa", "cnpj", "2026-11", "agora",
            new TotaisDoMes(1, 0m, -49.90m, -49.90m, 0, 0, 1, 0, 0),
            [], [], [], [new LancamentoDoMes(new DateOnly(2026, 11, 9), "Conta", "Venda", 10.00m)], []);

        var bytes = await cliente.PlanilhaDoFechamentoAsync(fechamento, CancellationToken.None);

        Assert.Equal("planilha", Encoding.UTF8.GetString(bytes));
        Assert.Equal("/fechamento/excel", rede.Pedido!.RequestUri!.PathAndQuery);
        Assert.Contains("\"saidas\":\"-49.90\"", rede.CorpoDoPedido);
        Assert.Contains("\"lancamentos_sem_par\":[{\"data\":\"2026-11-09\"", rede.CorpoDoPedido);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"detail": "O extrato deve estar em .ofx ou .csv."}""", "O extrato deve estar em .ofx ou .csv.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"detail": [{"loc": ["query"], "msg": "x"}]}""", "\"msg\"")]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, "arquivo grande", "arquivo grande")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"outro": 1}""", "outro")]
    public async Task Recusa_do_motor_vira_ArquivoRecusado(HttpStatusCode status, string corpo, string trecho)
    {
        var (cliente, _) = Criar(status, corpo);

        var erro = await Assert.ThrowsAsync<ArquivoRecusadoException>(() => Conciliar(cliente));

        Assert.Contains(trecho, erro.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "erro")]
    [InlineData(HttpStatusCode.OK, "null")]
    public async Task Erro_inesperado_vira_MotorIndisponivel(HttpStatusCode status, string corpo)
    {
        var (cliente, _) = Criar(status, corpo);

        await Assert.ThrowsAsync<MotorIndisponivelException>(() => Conciliar(cliente));
    }

    [Fact]
    public async Task Motor_fora_do_ar_vira_MotorIndisponivel()
    {
        var (cliente, _) = Criar(_ => throw new HttpRequestException("Connection refused"));

        var erro = await Assert.ThrowsAsync<MotorIndisponivelException>(() => Conciliar(cliente));

        Assert.IsType<HttpRequestException>(erro.InnerException);
    }

    [Fact]
    public async Task Demora_demais_vira_MotorIndisponivel()
    {
        var (cliente, _) = Criar(_ => throw new TaskCanceledException("timeout"));

        var erro = await Assert.ThrowsAsync<MotorIndisponivelException>(() => Conciliar(cliente));

        Assert.Contains("demorou", erro.Message);
    }
}
