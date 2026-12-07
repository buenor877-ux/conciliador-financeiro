namespace Conciliador.Api.Dominio;

/// <summary>
/// Fotografia de uma empresa, gerada todo dia pela tarefa agendada (RF16):
/// o que entrou no dia e o que continua esperando uma pessoa.
/// </summary>
public class RelatorioDiario
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }

    /// <summary>O dia a que o relatório se refere (horário de Brasília).</summary>
    public DateOnly Dia { get; init; }

    /// <summary>Importações enviadas no dia.</summary>
    public int Importacoes { get; set; }

    /// <summary>Das enviadas no dia, quantas falharam.</summary>
    public int Falhas { get; set; }

    // O que está em aberto na hora em que o relatório foi gerado (todas as importações).
    public int AConfirmar { get; set; }
    public int PendentesExtrato { get; set; }
    public int PendentesLancamentos { get; set; }

    public DateTimeOffset GeradoEm { get; set; }
}
