using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Conciliador.Api.Fila;

/// <summary>Configuração "Fila". Sem Url, a fila fica desligada e tudo é processado na hora.</summary>
public sealed class FilaOpcoes
{
    public string? Url { get; set; }

    /// <summary>A partir de quantos bytes (extrato + lançamentos) a importação vai para a fila.</summary>
    public long TamanhoMinimoEmBytes { get; set; } = 256 * 1024;

    public bool Ligada => !string.IsNullOrWhiteSpace(Url);
}

public interface IFilaDeConciliacao
{
    /// <summary>Esta importação deve ir para a fila?</summary>
    bool Aceita(long tamanhoEmBytes);

    Task PublicarAsync(Guid importacaoId, PedidoNaFila pedido, CancellationToken cancelamento);
}

/// <summary>O RabbitMQ está fora do ar ou não aceitou a mensagem. Vira HTTP 503.</summary>
public sealed class FilaIndisponivelException(string mensagem, Exception causa) : Exception(mensagem, causa);

/// <summary>
/// Publica os pedidos no RabbitMQ. Uma conexão por publicação: importações grandes são raras,
/// e assim não há conexão compartilhada para cuidar.
/// </summary>
public sealed class FilaRabbitMq(IOptions<FilaOpcoes> opcoes) : IFilaDeConciliacao
{
    public bool Aceita(long tamanhoEmBytes) =>
        opcoes.Value.Ligada && tamanhoEmBytes >= opcoes.Value.TamanhoMinimoEmBytes;

    public async Task PublicarAsync(Guid importacaoId, PedidoNaFila pedido, CancellationToken cancelamento)
    {
        var corpo = FormatoDaFila.Escrever(pedido);
        try
        {
            var fabrica = new ConnectionFactory { Uri = new Uri(opcoes.Value.Url!) };
            await using var conexao = await fabrica.CreateConnectionAsync(cancelamento);
            // Com confirmação de publicação, o await só termina quando o RabbitMQ guardou a mensagem.
            await using var canal = await conexao.CreateChannelAsync(
                new CreateChannelOptions(true, true), cancelamento);
            await Topologia.DeclararAsync(canal, cancelamento);
            var propriedades = new BasicProperties
            {
                CorrelationId = importacaoId.ToString(),
                ContentType = "application/json",
                ContentEncoding = "gzip",
                DeliveryMode = DeliveryModes.Persistent,
            };
            await canal.BasicPublishAsync(
                string.Empty, Topologia.Pedidos, mandatory: true, propriedades, corpo, cancelamento);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            throw new FilaIndisponivelException("Não foi possível falar com o RabbitMQ.", erro);
        }
    }
}
