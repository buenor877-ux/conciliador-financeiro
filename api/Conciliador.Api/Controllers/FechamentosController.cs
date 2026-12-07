using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Motor;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace Conciliador.Api.Controllers;

/// <summary>
/// Fechamento mensal (RF11): na tela, em Excel e em PDF. Qualquer perfil com acesso à empresa pode ler.
/// O parâmetro "mes" é "AAAA-MM"; sem ele, vale o mês mais recente com extrato.
/// </summary>
[ApiController]
[Route("empresas/{empresaId:guid}/fechamentos")]
[Produces("application/json")]
public sealed class FechamentosController(ServicoDeFechamento servico) : ControllerBase
{
    public const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string TipoPdf = "application/pdf";

    /// <summary>Meses que têm extrato, do mais novo para o mais antigo.</summary>
    [HttpGet]
    public Task<IReadOnlyList<string>> Meses(
        Guid empresaId, [FromServices] ConsultasDeFechamento consultas, CancellationToken cancelamento) =>
        consultas.MesesAsync(empresaId, cancelamento);

    /// <summary>Totais do mês, por conta e por categoria.</summary>
    [HttpGet("resumo")]
    [ProducesResponseType<FechamentoResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Resumo(Guid empresaId, string? mes, CancellationToken cancelamento) =>
        ComFechamento(empresaId, mes,
            f => Task.FromResult<IActionResult>(Ok(new FechamentoResposta(f.Mes, f.Resumo, f.Contas, f.Categorias))),
            cancelamento);

    /// <summary>Planilha com o resumo e todas as linhas. É montada pelo motor (openpyxl).</summary>
    [HttpGet("excel")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> Excel(
        Guid empresaId, string? mes, [FromServices] IClienteMotor motor, CancellationToken cancelamento) =>
        ComFechamento(empresaId, mes, async f => ServicoDeFechamento.CabeNoExcel(f)
            ? File(await motor.PlanilhaDoFechamentoAsync(f, cancelamento), TipoExcel, $"fechamento-{f.Mes}.xlsx")
            : Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Este mês é grande demais para o Excel.",
                detail: "O limite é de 100 mil linhas. O resumo continua disponível na tela e no PDF."),
            cancelamento);

    /// <summary>PDF com o resumo e o que ficou pendente.</summary>
    [HttpGet("pdf")]
    public Task<IActionResult> Pdf(Guid empresaId, string? mes, CancellationToken cancelamento) =>
        ComFechamento(empresaId, mes, f =>
            Task.FromResult<IActionResult>(File(FechamentoEmPdf.Gerar(f), TipoPdf, $"fechamento-{f.Mes}.pdf")),
            cancelamento);

    private async Task<IActionResult> ComFechamento(
        Guid empresaId, string? mes, Func<Fechamento, Task<IActionResult>> responder, CancellationToken cancelamento)
    {
        DateOnly escolhido;
        if (string.IsNullOrWhiteSpace(mes))
        {
            escolhido = await servico.MesPadraoAsync(empresaId, cancelamento);
        }
        else if (!ServicoDeFechamento.TentarLerMes(mes, out escolhido))
        {
            ModelState.AddModelError(nameof(mes), "Use o formato AAAA-MM, por exemplo 2026-11.");
            return ValidationProblem(ModelState);
        }

        var fechamento = await servico.MontarAsync(empresaId, escolhido, cancelamento);
        return fechamento is null ? NotFound() : await responder(fechamento);
    }
}
