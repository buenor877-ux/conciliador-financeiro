using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Importação de arquivos e consulta do resultado da conciliação.</summary>
[ApiController]
[Route("empresas/{empresaId:guid}")]
[Produces("application/json")]
public sealed class ImportacoesController(ConciliadorDbContext banco, ConsultasDeImportacao consultas)
    : ControllerBase
{
    /// <summary>
    /// Envia o extrato e os lançamentos. Arquivos pequenos: a API manda os dois ao motor, grava o resultado
    /// e devolve o resumo (201). Arquivos grandes vão para a fila (202, estado NaFila): consulte o resumo depois.
    /// O mesmo extrato não pode ser importado duas vezes na mesma conta (RF06). Administrador ou Analista.
    /// </summary>
    [HttpPost("contas/{contaId:guid}/importacoes")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ImportacaoResposta>(StatusCodes.Status201Created)]
    [ProducesResponseType<ImportacaoResposta>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Importar(
        Guid empresaId,
        Guid contaId,
        [FromForm] NovaImportacao pedido,
        [FromServices] ServicoDeImportacao servico,
        CancellationToken cancelamento)
    {
        var resultado = await servico.ImportarAsync(empresaId, contaId, pedido, cancelamento);
        return resultado.Situacao switch
        {
            SituacaoImportacao.ContaNaoEncontrada => NotFound(),
            SituacaoImportacao.Duplicada => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Este extrato já foi importado nesta conta.",
                detail: $"Importação existente: {resultado.ImportacaoExistente}"),
            SituacaoImportacao.Enfileirada => AcceptedAtAction(
                nameof(Obter),
                new { empresaId, id = resultado.Importacao!.Id },
                ImportacaoResposta.De(resultado.Importacao)),
            _ => CreatedAtAction(
                nameof(Obter),
                new { empresaId, id = resultado.Importacao!.Id },
                ImportacaoResposta.De(resultado.Importacao)),
        };
    }

    /// <summary>Lista as importações da empresa, da mais nova para a mais antiga.</summary>
    [HttpGet("importacoes")]
    public async Task<IReadOnlyList<ImportacaoResposta>> Listar(Guid empresaId, CancellationToken cancelamento)
    {
        var importacoes = await banco.Importacoes.AsNoTracking()
            .Where(i => i.EmpresaId == empresaId)
            .OrderByDescending(i => i.CriadaEm)
            .ToListAsync(cancelamento);
        return importacoes.Select(ImportacaoResposta.De).ToList();
    }

    /// <summary>Resumo de uma importação.</summary>
    [HttpGet("importacoes/{id:guid}")]
    [ProducesResponseType<ImportacaoResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportacaoResposta>> Obter(Guid empresaId, Guid id, CancellationToken cancelamento)
    {
        var importacao = await banco.Importacoes.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id && i.EmpresaId == empresaId, cancelamento);
        return importacao is null ? NotFound() : ImportacaoResposta.De(importacao);
    }

    /// <summary>Pares conciliados (exatos e prováveis), com as duas descrições lado a lado.</summary>
    [HttpGet("importacoes/{id:guid}/conciliacoes")]
    [ProducesResponseType<IReadOnlyList<ConciliacaoLinha>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Conciliacoes(Guid empresaId, Guid id, CancellationToken cancelamento) =>
        await Existe(empresaId, id, cancelamento)
            ? Ok(await consultas.ConciliacoesAsync(empresaId, id))
            : NotFound();

    /// <summary>Movimentos e lançamentos que ficaram sem par.</summary>
    [HttpGet("importacoes/{id:guid}/pendencias")]
    [ProducesResponseType<IReadOnlyList<PendenciaLinha>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Pendencias(Guid empresaId, Guid id, CancellationToken cancelamento) =>
        await Existe(empresaId, id, cancelamento)
            ? Ok(await consultas.PendenciasAsync(empresaId, id))
            : NotFound();

    /// <summary>Alertas: duplicidade, lançamento faltando, pagamento que não ocorreu e valor divergente.</summary>
    [HttpGet("importacoes/{id:guid}/alertas")]
    [ProducesResponseType<IReadOnlyList<AlertaResposta>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Alertas(Guid empresaId, Guid id, CancellationToken cancelamento)
    {
        if (!await Existe(empresaId, id, cancelamento))
        {
            return NotFound();
        }

        var alertas = await banco.Alertas.AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.ImportacaoId == id)
            .OrderBy(a => a.Tipo).ThenBy(a => a.Data)
            .Select(a => new AlertaResposta(
                a.Id, a.Tipo, a.Mensagem, a.MovimentoId, a.LancamentoId, a.Data, a.Valor, a.ValorLancamento, a.Descricao,
                // Resolvido: a linha sem par ganhou um par depois (conciliação à mão na tela).
                (a.Tipo == TipoAlerta.SemLancamento || a.Tipo == TipoAlerta.SemMovimento)
                && banco.Conciliacoes.Any(c => c.MovimentoId == a.MovimentoId || c.LancamentoId == a.LancamentoId)))
            .ToListAsync(cancelamento);
        return Ok(alertas);
    }

    private Task<bool> Existe(Guid empresaId, Guid id, CancellationToken cancelamento) =>
        banco.Importacoes.AnyAsync(i => i.Id == id && i.EmpresaId == empresaId, cancelamento);
}
