namespace Conciliador.Api.Dominio;

/// <summary>Divergência apontada pelo motor (duplicidade, tarifa sem lançamento...).</summary>
public class Alerta
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public Guid ImportacaoId { get; init; }
    public TipoAlerta Tipo { get; init; }
    public required string Mensagem { get; init; }
    public Guid? MovimentoId { get; init; }
    public Guid? LancamentoId { get; init; }
    public DateOnly Data { get; init; }
    public decimal Valor { get; init; }

    /// <summary>Só no alerta de valor divergente: o valor que está no lançamento.</summary>
    public decimal? ValorLancamento { get; init; }

    public required string Descricao { get; init; }
}

public enum TipoAlerta
{
    Duplicidade,
    SemLancamento,
    SemMovimento,
    ValorDivergente,
}
