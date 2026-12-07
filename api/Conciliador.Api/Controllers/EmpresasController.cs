using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Conciliador.Api.Validacao;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Controllers;

/// <summary>Cadastro de empresas (RF01). Cada usuário só enxerga as empresas a que tem acesso (RNF02).</summary>
[ApiController]
[Route("empresas")]
[Produces("application/json")]
public sealed class EmpresasController(
    ConciliadorDbContext banco, AcessoAEmpresas acesso, Auditor auditor, TimeProvider relogio) : ControllerBase
{
    /// <summary>Cadastra uma empresa. O CNPJ pode vir com ou sem pontuação. Só o Administrador.</summary>
    [HttpPost]
    [Authorize(Roles = Perfis.Administrador)]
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
        banco.Categorias.AddRange(Categoria.Padrao.Select(
            nome => new Categoria { EmpresaId = empresa.Id, Nome = nome, CriadaEm = empresa.CriadaEm }));
        auditor.Registrar(AcoesDeAuditoria.EmpresaCriada, empresa.Id, empresa.Id);
        await banco.SaveChangesAsync(cancelamento);
        return CreatedAtAction(nameof(Obter), new { empresaId = empresa.Id }, EmpresaResposta.De(empresa));
    }

    /// <summary>Lista, em ordem alfabética, as empresas que o usuário enxerga.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<EmpresaResposta>> Listar(CancellationToken cancelamento) =>
        await acesso.EmpresasVisiveis(User).OrderBy(e => e.Nome)
            .Select(e => new EmpresaResposta(e.Id, e.Nome, e.Cnpj, e.CriadaEm))
            .ToListAsync(cancelamento);

    /// <summary>Busca uma empresa pelo id.</summary>
    [HttpGet("{empresaId:guid}")]
    [ProducesResponseType<EmpresaResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmpresaResposta>> Obter(Guid empresaId, CancellationToken cancelamento)
    {
        var empresa = await banco.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == empresaId, cancelamento);
        return empresa is null ? NotFound() : EmpresaResposta.De(empresa);
    }
}
