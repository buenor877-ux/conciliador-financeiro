using Conciliador.Api.Dominio;

namespace Conciliador.Api.Contratos;

public sealed record PedidoLogin(string Email, string Senha);

/// <summary>Resposta do login: o token vai no cabeçalho "Authorization: Bearer ..." das próximas chamadas.</summary>
public sealed record TokenResposta(string Token, DateTimeOffset ExpiraEm, string Perfil, string Nome);

public sealed record EuResposta(
    Guid Id, string Nome, string Email, string Perfil, IReadOnlyList<EmpresaResposta> Empresas);

public sealed record TrocaDeSenha(string SenhaAtual, string NovaSenha);

public sealed record NovoUsuario(string Nome, string Email, string Senha, string Perfil);

public sealed record UsuarioResposta(
    Guid Id, string Nome, string Email, string Perfil, IReadOnlyList<Guid> Empresas, DateTimeOffset CriadoEm);

public sealed record AuditoriaLinha(
    Guid Id,
    DateTimeOffset Quando,
    Guid? UsuarioId,
    string? UsuarioEmail,
    string Acao,
    Guid? EmpresaId,
    Guid? EntidadeId,
    string? Detalhes,
    string? Ip)
{
    public static AuditoriaLinha De(RegistroDeAuditoria r) =>
        new(r.Id, r.Quando, r.UsuarioId, r.UsuarioEmail, r.Acao, r.EmpresaId, r.EntidadeId, r.Detalhes, r.Ip);
}
