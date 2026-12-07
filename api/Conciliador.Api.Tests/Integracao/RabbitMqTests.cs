using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Fila;
using Conciliador.Api.Tests.Apoio;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Testcontainers.RabbitMq;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// Ida e volta com um RabbitMQ de verdade: a API publica, um "motor" do teste responde
/// pela fila e a API grava. Também confere o destino de uma mensagem que falha sempre.
/// </summary>
[Collection("api")]
public sealed class RabbitMqTests(FabricaDaApi fabrica) : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
    private WebApplicationFactory<Program> _api = null!;
    private HttpClient _cliente = null!;
    private IConnection _conexao = null!;
    private IChannel _motor = null!;

    public async Task InitializeAsync()
    {
        await _rabbit.StartAsync();
        var url = _rabbit.GetConnectionString();
        var token = await fabrica.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin);

        _api = fabrica.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Fila:Url", url);
            builder.UseSetting("Fila:TamanhoMinimoEmBytes", "1");
            builder.ConfigureTestServices(servicos => servicos.AddSingleton<IFilaDeConciliacao, FilaRabbitMq>());
        });
        _cliente = _api.CreateClient();
        _cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        _conexao = await new ConnectionFactory { Uri = new Uri(url) }.CreateConnectionAsync();
        _motor = await _conexao.CreateChannelAsync();
        await Topologia.DeclararAsync(_motor, CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _motor.DisposeAsync();
        await _conexao.DisposeAsync();
        await _api.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Pedido_vai_ao_motor_e_o_resultado_volta_para_o_banco()
    {
        PedidoNaFila? recebido = null;
        await Atender(async entrega =>
        {
            recebido = FormatoDaFila.Ler<PedidoNaFila>(entrega.Body.ToArray());
            var resposta = new ResultadoNaFila("ok", null, MotorFalso.RespostaPadrao());
            await _motor.BasicPublishAsync(
                string.Empty, Topologia.Resultados, false,
                new BasicProperties { CorrelationId = entrega.BasicProperties.CorrelationId },
                FormatoDaFila.Escrever(resposta));
            await _motor.BasicAckAsync(entrega.DeliveryTag, false);
        });

        var rota = await Enviar();

        var importacao = await EsperarSairDaFila(rota);
        Assert.Equal(EstadoImportacao.Concluida, importacao.Estado);
        Assert.Equal(3, importacao.Resumo.Movimentos);
        Assert.Equal("extrato.ofx", recebido!.Extrato.Nome);
        Assert.NotEmpty(recebido.Extrato.Conteudo);
    }

    [Fact]
    public async Task Motor_que_cai_sempre_no_meio_manda_a_mensagem_para_as_mortas()
    {
        // O motor "cai" a cada entrega: o canal fecha sem confirmar, e o RabbitMQ entrega de novo.
        var rota = await Enviar();
        var entregas = 0;
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (entregas < 6 && DateTime.UtcNow < limite)
        {
            await using var canal = await _conexao.CreateChannelAsync();
            var mensagem = await canal.BasicGetAsync(Topologia.Pedidos, autoAck: false);
            if (mensagem is null)
            {
                if (entregas > 0)
                {
                    break;
                }

                await Task.Delay(200);
                continue;
            }

            entregas++;
        }

        var importacao = await EsperarSairDaFila(rota);
        Assert.Equal(EstadoImportacao.Falhou, importacao.Estado);
        Assert.Equal("Não foi possível processar os arquivos. Envie de novo.", importacao.Erro);
        Assert.InRange(entregas, 3, 5);
    }

    [Fact]
    public async Task Sem_rabbitmq_a_publicacao_avisa_que_a_fila_esta_indisponivel()
    {
        var fila = new FilaRabbitMq(Options.Create(new FilaOpcoes { Url = "amqp://localhost:1/" }));
        var arquivo = new Api.Motor.ArquivoEnviado("a.ofx", [1]);

        await Assert.ThrowsAsync<FilaIndisponivelException>(() =>
            fila.PublicarAsync(Guid.NewGuid(), new PedidoNaFila(arquivo, arquivo, 3, 60), CancellationToken.None));
    }

    private async Task Atender(Func<BasicDeliverEventArgs, Task> tratar)
    {
        var consumidor = new AsyncEventingBasicConsumer(_motor);
        consumidor.ReceivedAsync += (_, entrega) => tratar(entrega);
        await _motor.BasicConsumeAsync(Topologia.Pedidos, autoAck: false, consumidor);
    }

    private async Task<string> Enviar()
    {
        var empresa = await _cliente.CriarEmpresa();
        var conta = await _cliente.CriarConta(empresa.Id);
        var resposta = await _cliente.PostAsync(
            $"/empresas/{empresa.Id}/contas/{conta.Id}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        return resposta.Headers.Location!.AbsolutePath;
    }

    private async Task<ImportacaoResposta> EsperarSairDaFila(string rota)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var importacao = (await _cliente.GetFromJsonAsync<ImportacaoResposta>(rota, Json.Opcoes))!;
            if (importacao.Estado != EstadoImportacao.NaFila || DateTime.UtcNow > limite)
            {
                return importacao;
            }

            await Task.Delay(200);
        }
    }
}
