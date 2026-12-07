namespace Conciliador.Api.Dominio;

/// <summary>Categoria de gasto ou receita de uma empresa (ex.: "Tarifas bancárias").</summary>
public class Categoria
{
    /// <summary>Criadas junto com cada empresa. A empresa pode acrescentar outras.</summary>
    public static readonly IReadOnlyList<string> Padrao =
    [
        "Vendas e recebimentos",
        "Fornecedores",
        "Salários",
        "Tarifas bancárias",
        "Impostos",
        "Aluguel e contas fixas",
        "Outras",
    ];

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public required string Nome { get; init; }
    public DateTimeOffset CriadaEm { get; init; }
}

/// <summary>RF09: "se a descrição contém este texto, a categoria é esta".</summary>
public class RegraDeCategoria
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public required string Texto { get; init; }
    public Guid CategoriaId { get; init; }
    public DateTimeOffset CriadaEm { get; init; }
}

/// <summary>A categoria de uma linha do extrato e de onde ela veio. No máximo uma por movimento.</summary>
public class Categorizacao
{
    public Guid MovimentoId { get; init; }
    public Guid EmpresaId { get; init; }
    public Guid ImportacaoId { get; init; }
    public Guid CategoriaId { get; set; }
    public OrigemCategoria Origem { get; set; }

    /// <summary>De 0 a 100, só nas sugestões aprendidas.</summary>
    public decimal? Confianca { get; set; }
}

public enum OrigemCategoria
{
    /// <summary>Escolhida por uma pessoa. Nunca é sobrescrita, e é com ela que o sistema aprende.</summary>
    Manual,
    Regra,

    /// <summary>Aprendida com as correções anteriores (RF10).</summary>
    Sugestao,
}
