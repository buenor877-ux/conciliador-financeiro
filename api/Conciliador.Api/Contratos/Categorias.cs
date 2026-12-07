using System.Text.Json.Serialization;

namespace Conciliador.Api.Contratos;

public sealed record NovaCategoria(string Nome);

public sealed record CategoriaResposta(Guid Id, string Nome);

public sealed record NovaRegra(string Texto, [property: JsonRequired] Guid CategoriaId);

public sealed record RegraResposta(Guid Id, string Texto, Guid CategoriaId, string Categoria);

public sealed record CategoriaEscolhida([property: JsonRequired] Guid CategoriaId);

/// <summary>Linha do extrato com a categoria. A ordem é a das colunas do SELECT (Dapper).</summary>
public sealed record MovimentoCategorizado(
    Guid MovimentoId,
    DateOnly Data,
    decimal Valor,
    string Descricao,
    Guid? CategoriaId,
    string? Categoria,
    string? Origem,
    decimal? Confianca);

/// <summary>
/// Quantas linhas ganharam categoria por regra e por aprendizado.
/// SugestoesIndisponiveis: o motor não respondeu; só as regras foram aplicadas.
/// </summary>
public sealed record ResultadoDaCategorizacao(int PorRegra, int Sugeridas, bool SugestoesIndisponiveis);
