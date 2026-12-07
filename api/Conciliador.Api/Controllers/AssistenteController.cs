using System.Text.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Motor;
using Conciliador.Api.Seguranca;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>
/// Assistente com IA (RF17). Como o pedido leva informação para fora (mesmo mascarada),
/// só Administrador ou Analista podem fazer, e cada consulta fica na auditoria.
/// </summary>
[ApiController]
[Route("empresas/{empresaId:guid}/importacoes/{id:guid}/alertas/{alertaId:guid}/explicacao")]
[Produces("application/json")]
[Authorize(Policy = Perfis.PoliticaPodeEditar)]
public sealed class AssistenteController(ConciliadorDbContext banco, IClienteMotor motor, Auditor auditor)
    : ControllerBase
{
    /// <summary>Explica um alerta em português. O motor esconde os dados pessoais antes de chamar a IA.</summary>
    [HttpPost]
    [ProducesResponseType<ExplicacaoResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Explicar(
        Guid empresaId, Guid id, Guid alertaId, CancellationToken cancelamento)
    {
        var alerta = await banco.Alertas.AsNoTracking().FirstOrDefaultAsync(
            a => a.Id == alertaId && a.ImportacaoId == id && a.EmpresaId == empresaId, cancelamento);
        if (alerta is null)
        {
            return NotFound();
        }

        var tipo = JsonNamingPolicy.SnakeCaseLower.ConvertName(alerta.Tipo.ToString());
        var resposta = await motor.ExplicarAsync(
            new PedidoDeExplicacao(tipo, alerta.Data, alerta.Valor, alerta.ValorLancamento, alerta.Descricao),
            cancelamento);

        auditor.Registrar(AcoesDeAuditoria.AssistenteConsultado, empresaId, alerta.Id);
        await banco.SaveChangesAsync(cancelamento);
        return Ok(new ExplicacaoResposta(resposta.Explicacao, resposta.EnviadoParaIa, resposta.EtiquetaAlterada));
    }
}
