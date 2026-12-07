using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Cadastro de usuários e dos vínculos com empresas (RF13). Só o Administrador usa.</summary>
[ApiController]
[Route("usuarios")]
[Produces("application/json")]
[Authorize(Roles = Perfis.Administrador)]
public sealed class UsuariosController(
    UserManager<Usuario> usuarios,
    ConciliadorDbContext banco,
    Auditor auditor,
    TimeProvider relogio) : ControllerBase
{
    /// <summary>Cria um usuário com um perfil: Administrador, Analista ou Leitor.</summary>
    [HttpPost]
    [ProducesResponseType<UsuarioResposta>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Criar(NovoUsuario pedido, CancellationToken cancelamento)
    {
        var email = pedido.Email.Trim();
        var usuario = new Usuario
        {
            Nome = pedido.Nome.Trim(),
            Email = email,
            UserName = email,
            CriadoEm = relogio.Agora(),
        };

        // Usuário e perfil entram juntos: se o perfil falhar, o usuário também não fica.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        var criacao = await usuarios.CreateAsync(usuario, pedido.Senha);
        if (!criacao.Succeeded)
        {
            if (criacao.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Este e-mail já está em uso.");
            }

            foreach (var erro in criacao.Errors)
            {
                ModelState.AddModelError(erro.Code.StartsWith("Password") ? "Senha" : "Email", erro.Description);
            }

            return ValidationProblem(ModelState);
        }

        var perfil = await usuarios.AddToRoleAsync(usuario, pedido.Perfil);
        if (!perfil.Succeeded)
        {
            throw new InvalidOperationException("Não foi possível dar o perfil ao usuário novo.");
        }

        auditor.Registrar(AcoesDeAuditoria.UsuarioCriado, entidadeId: usuario.Id, detalhes: $"perfil {pedido.Perfil}");
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);

        return Created(
            $"/usuarios/{usuario.Id}",
            new UsuarioResposta(usuario.Id, usuario.Nome, email, pedido.Perfil, [], usuario.CriadoEm));
    }

    /// <summary>Lista os usuários com o perfil e as empresas de cada um.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<UsuarioResposta>> Listar(CancellationToken cancelamento) =>
        await banco.Users.AsNoTracking().OrderBy(u => u.Nome)
            .Select(u => new UsuarioResposta(
                u.Id,
                u.Nome,
                u.Email ?? string.Empty,
                (from up in banco.UserRoles
                 join p in banco.Roles on up.RoleId equals p.Id
                 where up.UserId == u.Id
                 select p.Name).FirstOrDefault() ?? string.Empty,
                banco.AcessosEmpresas.Where(a => a.UsuarioId == u.Id).Select(a => a.EmpresaId).ToList(),
                u.CriadoEm))
            .ToListAsync(cancelamento);

    /// <summary>Dá ao usuário acesso a uma empresa. Repetir não faz mal (idempotente).</summary>
    [HttpPut("{usuarioId:guid}/empresas/{empresaId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConcederAcesso(Guid usuarioId, Guid empresaId, CancellationToken cancelamento)
    {
        if (!await Existem(usuarioId, empresaId, cancelamento))
        {
            return NotFound();
        }

        if (!await banco.AcessosEmpresas.AnyAsync(
                a => a.UsuarioId == usuarioId && a.EmpresaId == empresaId, cancelamento))
        {
            banco.AcessosEmpresas.Add(new AcessoEmpresa
            {
                UsuarioId = usuarioId,
                EmpresaId = empresaId,
                ConcedidoEm = relogio.Agora(),
            });
            auditor.Registrar(AcoesDeAuditoria.AcessoConcedido, empresaId, usuarioId);
            await banco.SaveChangesAsync(cancelamento);
        }

        return NoContent();
    }

    /// <summary>Tira o acesso do usuário à empresa. Vale na hora, mesmo com token ainda válido.</summary>
    [HttpDelete("{usuarioId:guid}/empresas/{empresaId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoverAcesso(Guid usuarioId, Guid empresaId, CancellationToken cancelamento)
    {
        if (!await Existem(usuarioId, empresaId, cancelamento))
        {
            return NotFound();
        }

        var acesso = await banco.AcessosEmpresas.FirstOrDefaultAsync(
            a => a.UsuarioId == usuarioId && a.EmpresaId == empresaId, cancelamento);
        if (acesso is not null)
        {
            banco.AcessosEmpresas.Remove(acesso);
            auditor.Registrar(AcoesDeAuditoria.AcessoRemovido, empresaId, usuarioId);
            await banco.SaveChangesAsync(cancelamento);
        }

        return NoContent();
    }

    private async Task<bool> Existem(Guid usuarioId, Guid empresaId, CancellationToken cancelamento) =>
        await banco.Users.AnyAsync(u => u.Id == usuarioId, cancelamento)
        && await banco.Empresas.AnyAsync(e => e.Id == empresaId, cancelamento);
}
