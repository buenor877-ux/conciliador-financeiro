namespace Conciliador.Api.Dominio;

/// <summary>
/// Onde a importação está. As pequenas nascem Concluida; as grandes passam pela fila (ADR 0023).
/// Concluida é o primeiro valor: é também o padrão da coluna no banco.
/// </summary>
public enum EstadoImportacao
{
    Concluida,
    NaFila,
    Falhou,
}

/// <summary>
/// Um envio de extrato + lançamentos e o resultado da conciliação feita pelo motor.
/// O par (conta, hash do extrato) é único: o mesmo arquivo não entra duas vezes (RF06).
/// </summary>
public class Importacao
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public Guid ContaBancariaId { get; init; }
    public ContaBancaria? ContaBancaria { get; init; }

    public required string ArquivoExtrato { get; init; }
    public required string ArquivoLancamentos { get; init; }

    /// <summary>SHA-256 do conteúdo do arquivo, em hexadecimal.</summary>
    public required string HashExtrato { get; init; }

    public required string HashLancamentos { get; init; }

    // Regras usadas nesta conciliação
    public int DiasTolerancia { get; init; }
    public decimal SimilaridadeMinima { get; init; }

    public EstadoImportacao Estado { get; set; }

    /// <summary>Por que falhou, em português, para mostrar na tela. Vazio nos outros estados.</summary>
    public string? Erro { get; set; }

    // Resumo devolvido pelo motor
    public int TotalMovimentos { get; set; }
    public int TotalLancamentos { get; set; }
    public int Exatos { get; set; }
    public int Provaveis { get; set; }
    public int PendentesExtrato { get; set; }
    public int PendentesLancamentos { get; set; }
    public int TotalAlertas { get; set; }
    public decimal TaxaAutomatica { get; set; }

    public DateTimeOffset CriadaEm { get; init; }

    public List<Movimento> Movimentos { get; init; } = [];
    public List<Lancamento> Lancamentos { get; init; } = [];
    public List<Conciliacao> Conciliacoes { get; init; } = [];
    public List<Alerta> Alertas { get; init; } = [];
}
