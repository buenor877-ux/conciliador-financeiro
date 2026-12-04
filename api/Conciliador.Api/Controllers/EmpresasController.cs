using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Servicos;
using Conciliador.Api.Validacao;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Cadastro de empresas (RF01).</summary>
[ApiController]
[Route("empresas")]
[Produces("application/json")]
public sealed class EmpresasController(ConciliadorDbContext banco, TimeProvider relogio) : ControllerBase
{
    /// <summary>Cadastra uma empresa. O CNPJ pode vir com ou sem pontuação.</summary>
    [HttpPost]
    [ProducesResponseType<EmpresaResposta>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Criar(NovaEmpresa pedido, CancellationToken cancelamento)
    {
        var cnpj = Cnpj.SoDigitos(pedido.Cnpj);
        if (await banco.Empresas.AnyAsync(e => e.Cnpj == cnpj, cancelamento))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Já existe uma empresa com este CNPJ.");
        }

        var empresa = new Empresa { Nome = pedido.Nome.Trim(), Cnpj = cnpj, CriadaEm = relogio.Agora() };
        banco.Empresas.Add(empresa);
        await banco.SaveChangesAsync(cancelamento);
        return CreatedAtAction(nameof(Obter), new { id = empresa.Id }, EmpresaResposta.De(empresa));
    }

    /// <summary>Lista as empresas em ordem alfabética.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<EmpresaResposta>> Listar(CancellationToken cancelamento) =>
        await banco.Empresas.AsNoTracking().OrderBy(e => e.Nome)
            .Select(e => new EmpresaResposta(e.Id, e.Nome, e.Cnpj, e.CriadaEm))
            .ToListAsync(cancelamento);

    /// <summary>Busca uma empresa pelo id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmpresaResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmpresaResposta>> Obter(Guid id, CancellationToken cancelamento)
    {
        var empresa = await banco.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancelamento);
        return empresa is null ? NotFound() : EmpresaResposta.De(empresa);
    }
}
