using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conciliador.Api.Controllers;

/// <summary>
/// Revisão da conciliação pela pessoa (RF08): confirmar ou rejeitar um par provável,
/// desfazer um par e conciliar à mão o que ficou pendente. Administrador ou Analista.
/// </summary>
[ApiController]
[Route("empresas/{empresaId:guid}/importacoes/{id:guid}/conciliacoes")]
[Produces("application/json")]
[Authorize(Policy = Perfis.PoliticaPodeEditar)]
public sealed class ConciliacoesController(ConciliadorDbContext banco, Auditor auditor, TimeProvider relogio)
    : ControllerBase
{
    /// <summary>Confirma um par provável: ele passa de "Sugerida" para "Conciliada".</summary>
    [HttpPost("{conciliacaoId:guid}/confirmar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirmar(
        Guid empresaId, Guid id, Guid conciliacaoId, CancellationToken cancelamento)
    {
        var par = await Buscar(empresaId, id, conciliacaoId, cancelamento);
        if (par is null)
        {
            return NotFound();
        }

        if (par.Situacao != SituacaoConciliacao.Sugerida)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Este par já está conciliado.");
        }

        par.Situacao = SituacaoConciliacao.Conciliada;
        auditor.Registrar(AcoesDeAuditoria.ConciliacaoConfirmada, empresaId, par.Id);
        await banco.SaveChangesAsync(cancelamento);
        return NoContent();
    }

    /// <summary>
    /// Confirma de uma vez todos os pares prováveis desta importação (um arquivo grande tem milhares).
    /// </summary>
    [HttpPost("confirmar-todas")]
    [ProducesResponseType<ConfirmacaoEmLote>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConfirmarTodas(Guid empresaId, Guid id, CancellationToken cancelamento)
    {
        if (!await banco.Importacoes.AnyAsync(i => i.Id == id && i.EmpresaId == empresaId, cancelamento))
        {
            return NotFound();
        }

        var sugeridos = await banco.Conciliacoes
            .Where(c => c.ImportacaoId == id && c.EmpresaId == empresaId && c.Situacao == SituacaoConciliacao.Sugerida)
            .ToListAsync(cancelamento);
        foreach (var par in sugeridos)
        {
            par.Situacao = SituacaoConciliacao.Conciliada;
        }

        if (sugeridos.Count > 0)
        {
            auditor.Registrar(AcoesDeAuditoria.ConciliacaoConfirmada, empresaId, id, $"{sugeridos.Count} pares de uma vez");
            await banco.SaveChangesAsync(cancelamento);
        }

        return Ok(new ConfirmacaoEmLote(sugeridos.Count));
    }

    /// <summary>
    /// Rejeita um par provável ou desfaz qualquer par. O movimento e o lançamento voltam para os pendentes.
    /// </summary>
    [HttpDelete("{conciliacaoId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Desfazer(
        Guid empresaId, Guid id, Guid conciliacaoId, CancellationToken cancelamento)
    {
        var par = await Buscar(empresaId, id, conciliacaoId, cancelamento);
        if (par is null)
        {
            return NotFound();
        }

        banco.Conciliacoes.Remove(par);
        auditor.Registrar(
            AcoesDeAuditoria.ConciliacaoDesfeita, empresaId, par.Id, $"{par.Nivel}, {par.Situacao}");
        await banco.SaveChangesAsync(cancelamento);
        return NoContent();
    }

    /// <summary>
    /// Concilia à mão um movimento do extrato com um lançamento do financeiro, os dois pendentes
    /// e da mesma importação. Os valores podem ser diferentes (ex.: juros); a tela mostra a diferença.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<ConciliacaoLinha>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ConciliarAMao(
        Guid empresaId, Guid id, NovaConciliacaoManual pedido, CancellationToken cancelamento)
    {
        var movimento = await banco.Movimentos.AsNoTracking().FirstOrDefaultAsync(
            m => m.Id == pedido.MovimentoId && m.ImportacaoId == id && m.EmpresaId == empresaId, cancelamento);
        var lancamento = await banco.Lancamentos.AsNoTracking().FirstOrDefaultAsync(
            l => l.Id == pedido.LancamentoId && l.ImportacaoId == id && l.EmpresaId == empresaId, cancelamento);
        if (movimento is null || lancamento is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Movimento ou lançamento não encontrado nesta importação.");
        }

        var jaUsado = await banco.Conciliacoes.AnyAsync(
            c => c.MovimentoId == movimento.Id || c.LancamentoId == lancamento.Id, cancelamento);
        if (jaUsado)
        {
            return JaConciliado();
        }

        var par = new Conciliacao
        {
            EmpresaId = empresaId,
            ImportacaoId = id,
            MovimentoId = movimento.Id,
            LancamentoId = lancamento.Id,
            Nivel = NivelConciliacao.Manual,
            Situacao = SituacaoConciliacao.Conciliada,
            Similaridade = 0,
            CriadaEm = relogio.Agora(),
        };
        banco.Conciliacoes.Add(par);
        var diferenca = movimento.Valor - lancamento.Valor;
        auditor.Registrar(
            AcoesDeAuditoria.ConciliacaoManual, empresaId, par.Id,
            diferenca == 0 ? "valores iguais" : $"diferença de {diferenca:0.00}");
        try
        {
            await banco.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException erro) when (ViolouIndiceUnico(erro))
        {
            // Duas pessoas conciliaram a mesma linha ao mesmo tempo: o índice único do banco segurou.
            return JaConciliado();
        }

        return Created(
            $"/empresas/{empresaId}/importacoes/{id}/conciliacoes",
            new ConciliacaoLinha(
                par.Id, par.Nivel.ToString(), par.Situacao.ToString(), par.Similaridade, movimento.Valor,
                movimento.Data, movimento.Descricao, lancamento.Data, lancamento.Descricao, lancamento.Valor,
                movimento.Id, lancamento.Id));
    }

    private static bool ViolouIndiceUnico(DbUpdateException erro) =>
        erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private ObjectResult JaConciliado() => Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "O movimento ou o lançamento já faz parte de outro par.");

    private Task<Conciliacao?> Buscar(Guid empresaId, Guid importacaoId, Guid conciliacaoId, CancellationToken cancelamento) =>
        banco.Conciliacoes.FirstOrDefaultAsync(
            c => c.Id == conciliacaoId && c.ImportacaoId == importacaoId && c.EmpresaId == empresaId,
            cancelamento);
}
