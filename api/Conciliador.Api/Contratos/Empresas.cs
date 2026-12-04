using Conciliador.Api.Dominio;

namespace Conciliador.Api.Contratos;

// Contratos = o formato do que entra e sai pela API.
// Ficam separados das entidades para o banco poder mudar sem quebrar quem usa a API.

public sealed record NovaEmpresa(string Nome, string Cnpj);

public sealed record EmpresaResposta(Guid Id, string Nome, string Cnpj, DateTimeOffset CriadaEm)
{
    public static EmpresaResposta De(Empresa e) => new(e.Id, e.Nome, e.Cnpj, e.CriadaEm);
}

public sealed record NovaConta(string Banco, string Agencia, string Numero, string? Apelido);

public sealed record ContaResposta(
    Guid Id, Guid EmpresaId, string Banco, string Agencia, string Numero, string? Apelido, DateTimeOffset CriadaEm)
{
    public static ContaResposta De(ContaBancaria c) =>
        new(c.Id, c.EmpresaId, c.Banco, c.Agencia, c.Numero, c.Apelido, c.CriadaEm);
}
