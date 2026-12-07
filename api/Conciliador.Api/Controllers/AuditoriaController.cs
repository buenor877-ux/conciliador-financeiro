using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Trilha de auditoria (RF14): quem fez o quê e quando. Só o Administrador lê.</summary>
[ApiController]
[Route("auditoria")]
[Produces("application/json")]
[Authorize(Roles = Perfis.Administrador)]
public sealed class AuditoriaController(ConciliadorDbContext banco) : ControllerBase
{
    /// <summary>Últimos registros, do mais novo para o mais antigo. Filtros opcionais por empresa e ação.</summary>
    /// <param name="empresa">Id da empresa (opcional).</param>
    /// <param name="acao">Ação, ex.: login.falha (opcional).</param>
    /// <param name="limite">Quantos registros devolver: de 1 a 500 (padrão 100).</param>
    /// <param name="cancelamento">Cancelamento da requisição.</param>
    [HttpGet]
    public async Task<IReadOnlyList<AuditoriaLinha>> Listar(
        Guid? empresa, string? acao, int limite = 100, CancellationToken cancelamento = default)
    {
        var consulta = banco.Auditoria.AsNoTracking();
        if (empresa is not null)
        {
            consulta = consulta.Where(r => r.EmpresaId == empresa);
        }

        if (!string.IsNullOrWhiteSpace(acao))
        {
            consulta = consulta.Where(r => r.Acao == acao);
        }

        var registros = await consulta.OrderByDescending(r => r.Quando).ThenByDescending(r => r.Id)
            .Take(Math.Clamp(limite, 1, 500))
            .ToListAsync(cancelamento);
        return registros.Select(AuditoriaLinha.De).ToList();
    }
}
