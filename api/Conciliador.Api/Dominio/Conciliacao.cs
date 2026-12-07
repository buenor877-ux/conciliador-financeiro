namespace Conciliador.Api.Dominio;

/// <summary>
/// Par movimento × lançamento. Cada movimento e cada lançamento aparece
/// em no máximo uma conciliação (índices únicos no banco garantem o RF07).
/// </summary>
public class Conciliacao
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public Guid ImportacaoId { get; init; }
    public Guid MovimentoId { get; init; }
    public Movimento? Movimento { get; init; }
    public Guid LancamentoId { get; init; }
    public Lancamento? Lancamento { get; init; }

    public NivelConciliacao Nivel { get; init; }
    public SituacaoConciliacao Situacao { get; set; }

    /// <summary>Nota de 0 a 100 do rapidfuzz entre as descrições. Zero no par manual.</summary>
    public decimal Similaridade { get; init; }

    public DateTimeOffset CriadaEm { get; init; }
}

public enum NivelConciliacao
{
    Exato,
    Provavel,

    /// <summary>Par feito por uma pessoa na tela (RF08).</summary>
    Manual,
}

public enum SituacaoConciliacao
{
    /// <summary>Exato: conciliado sozinho.</summary>
    Conciliada,

    /// <summary>Provável: espera a pessoa confirmar ou rejeitar na tela (RF08).</summary>
    Sugerida,
}
