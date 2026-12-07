using Conciliador.Api.Contratos;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace Conciliador.Api.Controllers;

/// <summary>Painéis do Metabase dentro da tela (RF12).</summary>
[ApiController]
[Route("empresas/{empresaId:guid}/painel")]
[Produces("application/json")]
public sealed class PainelController(LinkDoPainel link) : ControllerBase
{
    /// <summary>
    /// Link temporário (30 minutos) do painel desta empresa.
    /// Endereço nulo: o Metabase não está configurado ou ainda está subindo.
    /// </summary>
    [HttpGet]
    public PainelResposta Obter(Guid empresaId) => new(link.Para(empresaId));
}
