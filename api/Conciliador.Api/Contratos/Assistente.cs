namespace Conciliador.Api.Contratos;

/// <summary>A explicação, e exatamente o texto que saiu para a IA (para a pessoa poder conferir).</summary>
public sealed record ExplicacaoResposta(string Explicacao, string EnviadoParaIa, bool EtiquetaAlterada);
