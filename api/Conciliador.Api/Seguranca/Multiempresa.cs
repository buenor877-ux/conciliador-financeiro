using System.Security.Claims;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Seguranca;

/// <summary>
/// Responde "esta pessoa pode ver esta empresa?" (RNF02).
/// O Administrador vê todas; os outros só as que têm uma linha em acessos_empresas.
/// A consulta é feita a cada requisição: tirar o acesso corta na hora, sem esperar o token vencer.
/// </summary>
public sealed class AcessoAEmpresas(ConciliadorDbContext banco)
{
    public async Task<bool> PodeAcessarAsync(ClaimsPrincipal usuario, Guid empresaId, CancellationToken cancelamento)
    {
        if (usuario.EhAdministrador())
        {
            return true;
        }

        var id = usuario.Id();
        return id is not null && await banco.AcessosEmpresas
            .AnyAsync(a => a.UsuarioId == id && a.EmpresaId == empresaId, cancelamento);
    }

    /// <summary>Empresas que a pessoa enxerga: todas para o Administrador, só as vinculadas para os outros.</summary>
    public IQueryable<Empresa> EmpresasVisiveis(ClaimsPrincipal usuario)
    {
        var empresas = banco.Empresas.AsNoTracking();
        if (usuario.EhAdministrador())
        {
            return empresas;
        }

        var id = usuario.Id() ?? Guid.Empty;
        return empresas.Where(e => banco.AcessosEmpresas.Any(a => a.UsuarioId == id && a.EmpresaId == e.Id));
    }
}

/// <summary>
/// Filtro global: toda rota com {empresaId} passa por aqui ANTES do controller.
/// Se a pessoa não tem acesso, responde 404 (e não 403) para não confirmar que a empresa existe.
/// Fica num lugar só de propósito: um endpoint novo já nasce protegido, sem depender de alguém lembrar.
/// O teste MultiempresaTests percorre todas as rotas com {empresaId} para provar isso.
/// </summary>
public sealed class FiltroDeEmpresa(AcessoAEmpresas acesso, ProblemDetailsFactory fabrica) : IAsyncAuthorizationFilter
{
    public const string ParametroDaRota = "empresaId";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext contexto)
    {
        if (!contexto.RouteData.Values.TryGetValue(ParametroDaRota, out var valor))
        {
            return;
        }

        var http = contexto.HttpContext;
        var podeVer = Guid.TryParse(valor?.ToString(), out var empresaId)
                      && http.User.Identity?.IsAuthenticated == true
                      && await acesso.PodeAcessarAsync(http.User, empresaId, http.RequestAborted);
        if (podeVer)
        {
            return;
        }

        var problema = fabrica.CreateProblemDetails(
            http, StatusCodes.Status404NotFound, title: "Empresa não encontrada.");
        contexto.Result = new ObjectResult(problema) { StatusCode = StatusCodes.Status404NotFound };
    }
}
