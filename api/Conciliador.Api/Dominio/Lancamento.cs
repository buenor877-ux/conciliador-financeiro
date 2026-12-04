namespace Conciliador.Api.Dominio;

/// <summary>Uma linha do contas a pagar/receber do financeiro.</summary>
public class Lancamento
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public Guid ImportacaoId { get; init; }

    /// <summary>Identificador que veio na planilha (coluna id ou gerado pelo motor).</summary>
    public required string IdExterno { get; init; }

    public DateOnly Data { get; init; }

    /// <summary>Recebimento positivo, pagamento negativo. Nunca float (RNF01).</summary>
    public decimal Valor { get; init; }

    public required string Descricao { get; init; }
}
