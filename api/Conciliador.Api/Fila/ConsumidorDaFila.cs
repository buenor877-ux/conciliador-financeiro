using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Conciliador.Api.Fila;

/// <summary>
/// Serviço de fundo da API: recebe os resultados do motor e as mensagens "mortas"
/// (as que falharam 3 vezes) e entrega ao ProcessadorDaFila. Confirma só depois de gravar.
/// </summary>
public sealed partial class ConsumidorDaFila(
    IOptions<FilaOpcoes> opcoes,
    IServiceScopeFactory escopos,
    ILogger<ConsumidorDaFila> log) : BackgroundService
{
    private static readonly TimeSpan EsperaParaReconectar = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan EsperaParaTentarDeNovo = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!opcoes.Value.Ligada)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumirAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception erro)
            {
                // RabbitMQ ainda subindo ou fora do ar: a API continua no ar e tenta de novo.
                LogSemConexao(log, erro.GetType().Name);
                await Task.Delay(EsperaParaReconectar, stoppingToken);
            }
        }
    }

    private async Task ConsumirAsync(CancellationToken cancelamento)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(opcoes.Value.Url!) };
        await using var conexao = await fabrica.CreateConnectionAsync(cancelamento);
        await using var canal = await conexao.CreateChannelAsync(cancellationToken: cancelamento);
        await canal.BasicQosAsync(0, 1, global: false, cancelamento);
        await Topologia.DeclararAsync(canal, cancelamento);

        await Assinar(canal, Topologia.Resultados, (processador, id, corpo) =>
            processador.ReceberResultadoAsync(id, corpo, cancelamento), cancelamento);
        await Assinar(canal, Topologia.Mortas, (processador, id, _) =>
            processador.FalharAsync(id, "Não foi possível processar os arquivos. Envie de novo.", cancelamento), cancelamento);

        // A biblioteca reconecta sozinha se a conexão cair; aqui só esperamos a API parar.
        await Task.Delay(Timeout.Infinite, cancelamento);
    }

    private async Task Assinar(
        IChannel canal,
        string fila,
        Func<ProcessadorDaFila, Guid, byte[], Task> tratar,
        CancellationToken cancelamento)
    {
        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += async (_, entrega) =>
        {
            try
            {
                if (Guid.TryParse(entrega.BasicProperties.CorrelationId, out var id))
                {
                    var corpo = entrega.Body.ToArray();
                    await using var escopo = escopos.CreateAsyncScope();
                    await tratar(escopo.ServiceProvider.GetRequiredService<ProcessadorDaFila>(), id, corpo);
                }

                await canal.BasicAckAsync(entrega.DeliveryTag, multiple: false, cancelamento);
            }
            catch (Exception erro)
            {
                LogFalhaAoTratar(log, erro, fila);
                await Task.Delay(EsperaParaTentarDeNovo, cancelamento);
                await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: true, cancelamento);
            }
        };
        await canal.BasicConsumeAsync(fila, autoAck: false, consumidor, cancelamento);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sem conexão com o RabbitMQ ({Erro}). Tentando de novo.")]
    private static partial void LogSemConexao(ILogger log, string erro);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao tratar uma mensagem da fila {Fila}")]
    private static partial void LogFalhaAoTratar(ILogger log, Exception erro, string fila);
}
