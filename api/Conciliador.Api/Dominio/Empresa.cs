namespace Conciliador.Api.Dominio;

/// <summary>Empresa cliente do sistema. Toda tabela aponta para uma empresa (RNF02).</summary>
public class Empresa
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Nome { get; set; }

    /// <summary>Só os 14 dígitos, sem pontuação.</summary>
    public required string Cnpj { get; set; }

    public DateTimeOffset CriadaEm { get; init; }
    public List<ContaBancaria> Contas { get; init; } = [];
}
