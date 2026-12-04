namespace Conciliador.Api.Dominio;

/// <summary>Conta bancária de uma empresa. Os extratos são importados por conta.</summary>
public class ContaBancaria
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; init; }
    public Empresa? Empresa { get; init; }

    /// <summary>Código do banco com 3 dígitos (ex.: 001, 237, 341).</summary>
    public required string Banco { get; set; }

    public required string Agencia { get; set; }
    public required string Numero { get; set; }
    public string? Apelido { get; set; }
    public DateTimeOffset CriadaEm { get; init; }
}
