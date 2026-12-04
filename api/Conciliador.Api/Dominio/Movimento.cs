namespace Conciliador.Api.Dominio;

/// <summary>Uma linha do extrato do banco.</summary>
public class Movimento
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public Guid ImportacaoId { get; init; }

    /// <summary>Identificador que veio no arquivo (FITID do OFX ou coluna id).</summary>
    public required string IdExterno { get; init; }

    public DateOnly Data { get; init; }

    /// <summary>Positivo = entrada, negativo = saída. Nunca float (RNF01).</summary>
    public decimal Valor { get; init; }

    public required string Descricao { get; init; }
}
