using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Login com e-mail e senha. Devolve o token JWT que abre as outras rotas.</summary>
[ApiController]
[Route("auth")]
[Produces("application/json")]
public sealed class AutenticacaoController(
    UserManager<Usuario> usuarios,
    IPasswordHasher<Usuario> hasher,
    GeradorDeToken gerador,
    AcessoAEmpresas acesso,
    Auditor auditor,
    ConciliadorDbContext banco) : ControllerBase
{
    private const string MensagemDeRecusa = "E-mail ou senha incorretos, ou acesso bloqueado temporariamente.";

    /// <summary>Hash de uma senha qualquer, usado quando o e-mail não existe (ver Entrar).</summary>
    private static string? _hashFalso;

    /// <summary>
    /// Entra no sistema. Depois de 5 senhas erradas a conta fica bloqueada por 15 minutos.
    /// A resposta de erro é sempre a mesma, para não revelar se o e-mail existe.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<TokenResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Entrar(PedidoLogin pedido, CancellationToken cancelamento)
    {
        var email = pedido.Email.Trim();
        var usuario = await usuarios.FindByEmailAsync(email);
        if (usuario is null)
        {
            // Confere a senha contra um hash falso para gastar o mesmo tempo:
            // assim nem o relógio entrega quais e-mails estão cadastrados.
            var falso = new Usuario { Nome = string.Empty };
            _hashFalso ??= hasher.HashPassword(falso, Guid.NewGuid().ToString());
            hasher.VerifyHashedPassword(falso, _hashFalso, pedido.Senha);
            return await Recusar(null, email, "e-mail não cadastrado", cancelamento);
        }

        if (await usuarios.IsLockedOutAsync(usuario))
        {
            return await Recusar(usuario, email, "conta bloqueada", cancelamento);
        }

        if (!await usuarios.CheckPasswordAsync(usuario, pedido.Senha))
        {
            await usuarios.AccessFailedAsync(usuario);
            var motivo = await usuarios.IsLockedOutAsync(usuario) ? "senha errada; conta bloqueada" : "senha errada";
            return await Recusar(usuario, email, motivo, cancelamento);
        }

        var perfil = (await usuarios.GetRolesAsync(usuario)).FirstOrDefault();
        if (perfil is null)
        {
            return await Recusar(usuario, email, "usuário sem perfil", cancelamento);
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);
        var token = gerador.Gerar(usuario, perfil);
        auditor.Registrar(AcoesDeAuditoria.LoginSucesso, usuarioId: usuario.Id, usuarioEmail: usuario.Email);
        await banco.SaveChangesAsync(cancelamento);
        return Ok(new TokenResposta(token.Token, token.ExpiraEm, perfil, usuario.Nome));
    }

    /// <summary>Quem sou eu: dados do usuário logado e as empresas que ele enxerga.</summary>
    [HttpGet("eu")]
    [ProducesResponseType<EuResposta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Eu(CancellationToken cancelamento)
    {
        var usuario = User.Id() is { } id ? await usuarios.FindByIdAsync(id.ToString()) : null;
        if (usuario is null)
        {
            return Unauthorized();
        }

        var empresas = await acesso.EmpresasVisiveis(User).OrderBy(e => e.Nome)
            .Select(e => new EmpresaResposta(e.Id, e.Nome, e.Cnpj, e.CriadaEm))
            .ToListAsync(cancelamento);
        var perfil = User.FindFirst(Reivindicacoes.Perfil)?.Value ?? string.Empty;
        return Ok(new EuResposta(usuario.Id, usuario.Nome, usuario.Email ?? string.Empty, perfil, empresas));
    }

    /// <summary>Troca a própria senha. Pede a senha atual; a nova segue as mesmas regras do cadastro.</summary>
    [HttpPost("senha")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TrocarSenha(TrocaDeSenha pedido, CancellationToken cancelamento)
    {
        var usuario = User.Id() is { } id ? await usuarios.FindByIdAsync(id.ToString()) : null;
        if (usuario is null)
        {
            return Unauthorized();
        }

        var troca = await usuarios.ChangePasswordAsync(usuario, pedido.SenhaAtual, pedido.NovaSenha);
        if (!troca.Succeeded)
        {
            foreach (var erro in troca.Errors)
            {
                var campo = erro.Code == "PasswordMismatch" ? "SenhaAtual" : "NovaSenha";
                ModelState.AddModelError(campo, erro.Description);
            }

            return ValidationProblem(ModelState);
        }

        auditor.Registrar(AcoesDeAuditoria.SenhaTrocada, usuarioId: usuario.Id, usuarioEmail: usuario.Email);
        await banco.SaveChangesAsync(cancelamento);
        return NoContent();
    }

    /// <summary>Registra a tentativa com o motivo real (só o administrador vê) e devolve a mensagem genérica.</summary>
    private async Task<IActionResult> Recusar(
        Usuario? usuario, string email, string motivo, CancellationToken cancelamento)
    {
        auditor.Registrar(AcoesDeAuditoria.LoginFalha, detalhes: motivo, usuarioId: usuario?.Id, usuarioEmail: email);
        await banco.SaveChangesAsync(cancelamento);
        return Problem(statusCode: StatusCodes.Status401Unauthorized, title: MensagemDeRecusa);
    }
}
