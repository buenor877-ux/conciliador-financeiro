using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Conciliador.Api.Validacao;

/// <summary>
/// Antes de cada ação, procura um validador (IValidator) para cada argumento.
/// Se algum falhar, responde 400 com a lista de erros no padrão ProblemDetails
/// e o controller nem chega a rodar.
/// </summary>
public sealed class FiltroDeValidacao(IServiceProvider servicos, ProblemDetailsFactory fabrica)
    : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext contexto, ActionExecutionDelegate proximo)
    {
        foreach (var argumento in contexto.ActionArguments.Values)
        {
            if (argumento is null)
            {
                continue;
            }

            var tipoValidador = typeof(IValidator<>).MakeGenericType(argumento.GetType());
            if (servicos.GetService(tipoValidador) is not IValidator validador)
            {
                continue;
            }

            var resultado = await validador.ValidateAsync(
                new ValidationContext<object>(argumento), contexto.HttpContext.RequestAborted);
            foreach (var erro in resultado.Errors)
            {
                contexto.ModelState.AddModelError(erro.PropertyName, erro.ErrorMessage);
            }
        }

        if (!contexto.ModelState.IsValid)
        {
            var problema = fabrica.CreateValidationProblemDetails(contexto.HttpContext, contexto.ModelState);
            contexto.Result = new ObjectResult(problema) { StatusCode = problema.Status };
            return;
        }

        await proximo();
    }
}
