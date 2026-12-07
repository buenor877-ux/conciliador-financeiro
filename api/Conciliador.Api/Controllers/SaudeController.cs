using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Conciliador.Api.Controllers;

/// <summary>Diz se a API está no ar. Usado pelo Docker e pelo monitoramento.</summary>
[ApiController]
[Route("saude")]
[AllowAnonymous]
public class SaudeController : ControllerBase
{
    [HttpGet]
    public ActionResult<RespostaSaude> Get() => Ok(new RespostaSaude("ok", "api"));
}

/// <summary>Corpo da resposta de /saude.</summary>
public record RespostaSaude(string Status, string Servico);
