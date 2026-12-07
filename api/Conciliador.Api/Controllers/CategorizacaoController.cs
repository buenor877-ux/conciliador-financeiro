using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Categoria de cada linha do extrato de uma importação (RF09 e RF10).</summary>
[ApiController]
[Route("empresas/{empresaId:guid}/importacoes/{id:guid}")]
[Produces("application/json")]
public sealed class CategorizacaoController(
    ConciliadorDbContext banco,
    ConsultasDeImportacao consultas,
    ServicoDeCategorizacao categorizacao,
    Auditor auditor) : ControllerBase
{
    /// <summary>Linhas do extrato com a categoria e a origem dela (Manual, Regra ou Sugestao).</summary>
    [HttpGet("movimentos")]
    [ProducesResponseType<IReadOnlyList<MovimentoCategorizado>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Movimentos(Guid empresaId, Guid id, CancellationToken cancelamento) =>
        await Existe(empresaId, id, cancelamento)
            ? Ok(await consultas.MovimentosCategorizadosAsync(empresaId, id))
            : NotFound();

    /// <summary>Aplica de novo as regras e as sugestões. Não mexe no que foi escolhido à mão.</summary>
    [HttpPost("categorizar")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType<ResultadoDaCategorizacao>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Categorizar(Guid empresaId, Guid id, CancellationToken cancelamento) =>
        await Existe(empresaId, id, cancelamento)
            ? Ok(await categorizacao.CategorizarAsync(empresaId, id, cancelamento))
            : NotFound();

    /// <summary>
    /// Escolhe a categoria de uma linha. O sistema aprende com a correção e já sugere
    /// a mesma categoria para as linhas parecidas desta importação. Administrador ou Analista.
    /// </summary>
    [HttpPut("movimentos/{movimentoId:guid}/categoria")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType<ResultadoDaCategorizacao>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Corrigir(
        Guid empresaId, Guid id, Guid movimentoId, CategoriaEscolhida pedido, CancellationToken cancelamento)
    {
        var categoria = await banco.Categorias.AsNoTracking().FirstOrDefaultAsync(
            c => c.Id == pedido.CategoriaId && c.EmpresaId == empresaId, cancelamento);
        if (categoria is null || !await ExisteMovimento(empresaId, id, movimentoId, cancelamento))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Linha ou categoria não encontrada.");
        }

        await using (var transacao = await banco.Database.BeginTransactionAsync(cancelamento))
        {
            await ServicoDeCategorizacao.TravarAsync(banco, id, cancelamento);
            var atual = await banco.Categorizacoes.FirstOrDefaultAsync(c => c.MovimentoId == movimentoId, cancelamento);
            if (atual is null)
            {
                atual = new Categorizacao { MovimentoId = movimentoId, EmpresaId = empresaId, ImportacaoId = id };
                banco.Categorizacoes.Add(atual);
            }

            atual.CategoriaId = categoria.Id;
            atual.Origem = OrigemCategoria.Manual;
            atual.Confianca = null;
            auditor.Registrar(AcoesDeAuditoria.CategoriaCorrigida, empresaId, movimentoId, categoria.Nome);
            await banco.SaveChangesAsync(cancelamento);
            await transacao.CommitAsync(cancelamento);
        }

        return Ok(await categorizacao.CategorizarAsync(empresaId, id, cancelamento));
    }

    /// <summary>Desfaz a escolha manual de uma linha: ela volta a seguir as regras e as sugestões.</summary>
    [HttpDelete("movimentos/{movimentoId:guid}/categoria")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType<ResultadoDaCategorizacao>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Limpar(
        Guid empresaId, Guid id, Guid movimentoId, CancellationToken cancelamento)
    {
        if (!await ExisteMovimento(empresaId, id, movimentoId, cancelamento))
        {
            return NotFound();
        }

        var atual = await banco.Categorizacoes.FirstOrDefaultAsync(
            c => c.MovimentoId == movimentoId && c.EmpresaId == empresaId, cancelamento);
        if (atual is { Origem: OrigemCategoria.Manual })
        {
            // Apagar e registrar na auditoria entram juntos (ADR 0021).
            banco.Categorizacoes.Remove(atual);
            auditor.Registrar(AcoesDeAuditoria.CategoriaCorrigida, empresaId, movimentoId, "escolha desfeita");
            await banco.SaveChangesAsync(cancelamento);
        }

        return Ok(await categorizacao.CategorizarAsync(empresaId, id, cancelamento));
    }

    private Task<bool> Existe(Guid empresaId, Guid id, CancellationToken cancelamento) =>
        banco.Importacoes.AnyAsync(i => i.Id == id && i.EmpresaId == empresaId, cancelamento);

    private Task<bool> ExisteMovimento(Guid empresaId, Guid id, Guid movimentoId, CancellationToken cancelamento) =>
        banco.Movimentos.AnyAsync(
            m => m.Id == movimentoId && m.ImportacaoId == id && m.EmpresaId == empresaId, cancelamento);
}
