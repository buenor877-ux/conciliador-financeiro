namespace Conciliador.Api.Motor;

// Formato da resposta de POST /conciliar do motor Python (docs/05_formatos.md).
// O JSON vem em snake_case; os valores em dinheiro vêm como texto ("1174.95")
// e são lidos direto para decimal, sem passar por float (ADR 0016).

public sealed record RespostaMotor(
    ResumoMotor Resumo,
    IReadOnlyList<ParMotor> Pares,
    IReadOnlyList<AlertaMotor> Alertas,
    IReadOnlyList<LinhaMotor> Movimentos,
    IReadOnlyList<LinhaMotor> Lancamentos);

public sealed record ResumoMotor(
    int MovimentosExtrato,
    int Lancamentos,
    int Exatos,
    int Provaveis,
    int PendentesExtrato,
    int PendentesLancamentos,
    int Alertas,
    decimal TaxaAutomatica);

public sealed record ParMotor(string Nivel, string ExtratoId, string LancamentoId, decimal Similaridade);

public sealed record AlertaMotor(
    string Tipo,
    string Mensagem,
    string? ExtratoId,
    string? LancamentoId,
    DateOnly Data,
    decimal Valor,
    decimal? ValorLancamento,
    string Descricao);

public sealed record LinhaMotor(string Id, DateOnly Data, decimal Valor, string Descricao);

/// <summary>Arquivo já lido para a memória, pronto para enviar ao motor.</summary>
public sealed record ArquivoEnviado(string Nome, byte[] Conteudo);

public sealed record ParametrosConciliacao(int DiasTolerancia, decimal SimilaridadeMinima);
