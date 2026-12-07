using Microsoft.AspNetCore.Identity;

namespace Conciliador.Api.Dominio;

/// <summary>
/// Pessoa que entra no sistema. O ASP.NET Identity cuida do e-mail, do hash da senha
/// e do bloqueio por tentativas erradas; aqui só acrescentamos o nome e a data de criação.
/// </summary>
public class Usuario : IdentityUser<Guid>
{
    public Usuario()
    {
        Id = Guid.CreateVersion7();
        SecurityStamp = Guid.NewGuid().ToString();
    }

    public required string Nome { get; set; }
    public DateTimeOffset CriadoEm { get; init; }
}

/// <summary>
/// Os três perfis do sistema (RF13).
/// O perfil diz O QUE a pessoa pode fazer; o vínculo com a empresa diz ONDE.
/// </summary>
public static class Perfis
{
    /// <summary>Faz tudo e vê todas as empresas: cadastra empresas, usuários e lê a auditoria.</summary>
    public const string Administrador = "Administrador";

    /// <summary>Trabalha nas empresas a que tem acesso: cadastra contas e importa arquivos.</summary>
    public const string Analista = "Analista";

    /// <summary>Só consulta as empresas a que tem acesso.</summary>
    public const string Leitor = "Leitor";

    public static readonly IReadOnlyList<string> Todos = [Administrador, Analista, Leitor];

    /// <summary>Política de autorização: quem pode gravar dados de uma empresa.</summary>
    public const string PoliticaPodeEditar = "PodeEditar";
}

/// <summary>Liga um usuário a uma empresa (RNF02). Sem esta linha, a empresa não existe para ele.</summary>
public class AcessoEmpresa
{
    public Guid UsuarioId { get; init; }
    public Guid EmpresaId { get; init; }
    public DateTimeOffset ConcedidoEm { get; init; }
}
