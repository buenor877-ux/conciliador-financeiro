using System.IO.Compression;
using System.Text.Json;
using Conciliador.Api.Motor;
using RabbitMQ.Client;

namespace Conciliador.Api.Fila;

/// <summary>Pedido que vai para a fila. O motor lê o mesmo formato (motor/src/motor/fila.py).</summary>
public sealed record PedidoNaFila(
    ArquivoEnviado Extrato,
    ArquivoEnviado Lancamentos,
    int DiasTolerancia,
    decimal SimilaridadeMinima);

/// <summary>Resposta do motor: situação "ok" com o resultado, ou "erro" com o motivo.</summary>
public sealed record ResultadoNaFila(string Situacao, string? Erro, RespostaMotor? Resultado);

/// <summary>JSON em snake_case, compactado com gzip: um extrato de 50 mil linhas cai para poucos MB.</summary>
public static class FormatoDaFila
{
    public static byte[] Escrever<T>(T mensagem)
    {
        using var destino = new MemoryStream();
        using (var gzip = new GZipStream(destino, CompressionLevel.Fastest))
        {
            JsonSerializer.Serialize(gzip, mensagem, ClienteMotor.OpcoesJson);
        }

        return destino.ToArray();
    }

    public static T Ler<T>(byte[] corpo)
    {
        using var gzip = new GZipStream(new MemoryStream(corpo), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<T>(gzip, ClienteMotor.OpcoesJson)
            ?? throw new JsonException("Mensagem vazia.");
    }
}

/// <summary>Nomes e regras das filas. Precisam ser iguais aos do motor, senão o RabbitMQ recusa.</summary>
public static class Topologia
{
    public const string Pedidos = "conciliacao.pedidos";
    public const string Resultados = "conciliacao.resultados";
    public const string Mortas = "conciliacao.mortas";

    public static async Task DeclararAsync(IChannel canal, CancellationToken cancelamento)
    {
        await canal.QueueDeclareAsync(
            Mortas, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-queue-type"] = "quorum" },
            cancellationToken: cancelamento);

        // Depois de 3 entregas sem confirmação, a mensagem vai para as mortas.
        var argumentos = new Dictionary<string, object?>
        {
            ["x-queue-type"] = "quorum",
            ["x-delivery-limit"] = 3,
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = Mortas,
        };
        foreach (var fila in new[] { Pedidos, Resultados })
        {
            await canal.QueueDeclareAsync(
                fila, durable: true, exclusive: false, autoDelete: false, arguments: argumentos,
                cancellationToken: cancelamento);
        }
    }
}
