using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Contas bancárias de uma empresa (RF02).</summary>
[ApiController]
[Route("empresas/{empresaId:guid}/contas")]
[Produces("application/json")]
public sealed class ContasBancariasController(ConciliadorDbContext banco, Auditor auditor, TimeProvider relogio)
    : ControllerBase
{
    /// <summary>Cadastra uma conta bancária na empresa. Administrador ou Analista.</summary>
    [HttpPost]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType<ContaResposta>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Criar(Guid empresaId, NovaConta pedido, CancellationToken cancelamento)
    {
        if (!await banco.Empresas.AnyAsync(e => e.Id == empresaId, cancelamento))
        {
            return NotFound();
        }

        var repetida = await banco.ContasBancarias.AnyAsync(
            c => c.EmpresaId == empresaId && c.Banco == pedido.Banco
                 && c.Agencia == pedido.Agencia && c.Numero == pedido.Numero,
            cancelamento);
        if (repetida)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Esta conta já está cadastrada.");
        }

        var conta = new ContaBancaria
        {
            EmpresaId = empresaId,
            Banco = pedido.Banco,
            Agencia = pedido.Agencia,
            Numero = pedido.Numero,
            Apelido = string.IsNullOrWhiteSpace(pedido.Apelido) ? null : pedido.Apelido.Trim(),
            CriadaEm = relogio.Agora(),
        };
        banco.ContasBancarias.Add(conta);
        auditor.Registrar(AcoesDeAuditoria.ContaCriada, empresaId, conta.Id);
        await banco.SaveChangesAsync(cancelamento);
        return Created($"/empresas/{empresaId}/contas/{conta.Id}", ContaResposta.De(conta));
    }

    /// <summary>Lista as contas da empresa.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ContaResposta>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar(Guid empresaId, CancellationToken cancelamento)
    {
        if (!await banco.Empresas.AnyAsync(e => e.Id == empresaId, cancelamento))
        {
            return NotFound();
        }

        var contas = await banco.ContasBancarias.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId)
            .OrderBy(c => c.Banco).ThenBy(c => c.Agencia).ThenBy(c => c.Numero)
            .Select(c => new ContaResposta(c.Id, c.EmpresaId, c.Banco, c.Agencia, c.Numero, c.Apelido, c.CriadaEm))
            .ToListAsync(cancelamento);
        return Ok(contas);
    }
}
