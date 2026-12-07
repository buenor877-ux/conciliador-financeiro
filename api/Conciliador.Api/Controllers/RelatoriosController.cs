using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Relatórios diários gerados pela tarefa agendada (RF16).</summary>
[ApiController]
[Route("empresas/{empresaId:guid}/relatorios-diarios")]
[Produces("application/json")]
public sealed class RelatoriosController(ConciliadorDbContext banco) : ControllerBase
{
    /// <summary>Os últimos 30 relatórios da empresa, do dia mais recente para o mais antigo.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<RelatorioDiarioResposta>> Listar(Guid empresaId, CancellationToken cancelamento) =>
        await banco.RelatoriosDiarios.AsNoTracking()
            .Where(r => r.EmpresaId == empresaId)
            .OrderByDescending(r => r.Dia)
            .Take(30)
            .Select(r => new RelatorioDiarioResposta(
                r.Dia, r.Importacoes, r.Falhas, r.AConfirmar, r.PendentesExtrato, r.PendentesLancamentos, r.GeradoEm))
            .ToListAsync(cancelamento);
}
