using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Categorias e regras de uma empresa (RF09).</summary>
[ApiController]
[Route("empresas/{empresaId:guid}")]
[Produces("application/json")]
public sealed class CategoriasController(ConciliadorDbContext banco, Auditor auditor, TimeProvider relogio)
    : ControllerBase
{
    [HttpGet("categorias")]
    public async Task<IReadOnlyList<CategoriaResposta>> Categorias(Guid empresaId, CancellationToken cancelamento) =>
        await banco.Categorias.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId)
            .OrderBy(c => c.Nome)
            .Select(c => new CategoriaResposta(c.Id, c.Nome))
            .ToListAsync(cancelamento);

    /// <summary>Acrescenta uma categoria. Administrador ou Analista.</summary>
    [HttpPost("categorias")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType<CategoriaResposta>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CriarCategoria(
        Guid empresaId, NovaCategoria pedido, CancellationToken cancelamento)
    {
        if (!await banco.Empresas.AnyAsync(e => e.Id == empresaId, cancelamento))
        {
            return NotFound();
        }

        var nome = pedido.Nome.Trim();
        var existentes = await banco.Categorias.Where(c => c.EmpresaId == empresaId)
            .Select(c => c.Nome).ToListAsync(cancelamento);
        if (existentes.Any(n => TextoDeRegra.Normalizar(n) == TextoDeRegra.Normalizar(nome)))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Esta categoria já existe.");
        }

        var categoria = new Categoria { EmpresaId = empresaId, Nome = nome, CriadaEm = relogio.Agora() };
        banco.Categorias.Add(categoria);
        auditor.Registrar(AcoesDeAuditoria.CategoriaCriada, empresaId, categoria.Id, nome);
        await banco.SaveChangesAsync(cancelamento);
        return Created($"/empresas/{empresaId}/categorias", new CategoriaResposta(categoria.Id, categoria.Nome));
    }

    [HttpGet("regras")]
    public async Task<IReadOnlyList<RegraResposta>> Regras(Guid empresaId, CancellationToken cancelamento) =>
        await banco.RegrasDeCategoria.AsNoTracking()
            .Where(r => r.EmpresaId == empresaId)
            .OrderBy(r => r.Texto)
            .Join(banco.Categorias, r => r.CategoriaId, c => c.Id,
                (r, c) => new RegraResposta(r.Id, r.Texto, c.Id, c.Nome))
            .ToListAsync(cancelamento);

    /// <summary>Cria a regra "descrição contém o texto → categoria". Administrador ou Analista.</summary>
    [HttpPost("regras")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType<RegraResposta>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CriarRegra(Guid empresaId, NovaRegra pedido, CancellationToken cancelamento)
    {
        var categoria = await banco.Categorias.AsNoTracking().FirstOrDefaultAsync(
            c => c.Id == pedido.CategoriaId && c.EmpresaId == empresaId, cancelamento);
        if (categoria is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Categoria não encontrada nesta empresa.");
        }

        var texto = TextoDeRegra.Normalizar(pedido.Texto);
        if (await banco.RegrasDeCategoria.AnyAsync(r => r.EmpresaId == empresaId && r.Texto == texto, cancelamento))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Já existe uma regra com este texto.");
        }

        var regra = new RegraDeCategoria
        {
            EmpresaId = empresaId,
            Texto = texto,
            CategoriaId = categoria.Id,
            CriadaEm = relogio.Agora(),
        };
        banco.RegrasDeCategoria.Add(regra);
        auditor.Registrar(AcoesDeAuditoria.RegraCriada, empresaId, regra.Id, $"{texto} → {categoria.Nome}");
        await banco.SaveChangesAsync(cancelamento);
        return Created(
            $"/empresas/{empresaId}/regras", new RegraResposta(regra.Id, regra.Texto, categoria.Id, categoria.Nome));
    }

    /// <summary>Remove uma regra. As categorias já dadas só mudam quando se categoriza de novo.</summary>
    [HttpDelete("regras/{regraId:guid}")]
    [Authorize(Policy = Perfis.PoliticaPodeEditar)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoverRegra(Guid empresaId, Guid regraId, CancellationToken cancelamento)
    {
        var regra = await banco.RegrasDeCategoria.FirstOrDefaultAsync(
            r => r.Id == regraId && r.EmpresaId == empresaId, cancelamento);
        if (regra is null)
        {
            return NotFound();
        }

        banco.RegrasDeCategoria.Remove(regra);
        auditor.Registrar(AcoesDeAuditoria.RegraRemovida, empresaId, regra.Id, regra.Texto);
        await banco.SaveChangesAsync(cancelamento);
        return NoContent();
    }
}
