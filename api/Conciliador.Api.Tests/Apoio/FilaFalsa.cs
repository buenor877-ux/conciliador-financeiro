using Conciliador.Api.Fila;

namespace Conciliador.Api.Tests.Apoio;

/// <summary>Faz o papel do RabbitMQ: guarda o que foi publicado ou finge estar fora do ar.</summary>
public sealed class FilaFalsa : IFilaDeConciliacao
{
    public bool Ligada { get; set; }
    public bool ForaDoAr { get; set; }
    public List<(Guid ImportacaoId, PedidoNaFila Pedido)> Publicados { get; } = [];

    public void Restaurar()
    {
        Ligada = false;
        ForaDoAr = false;
        Publicados.Clear();
    }

    public bool Aceita(long tamanhoEmBytes) => Ligada;

    public Task PublicarAsync(Guid importacaoId, PedidoNaFila pedido, CancellationToken cancelamento)
    {
        if (ForaDoAr)
        {
            throw new FilaIndisponivelException("Fila fora do ar (teste).", new IOException());
        }

        Publicados.Add((importacaoId, pedido));
        return Task.CompletedTask;
    }
}
