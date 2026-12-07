using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Conciliador.Api.Erros;

/// <summary>
/// Converte os erros do motor e da fila em respostas HTTP no padrão ProblemDetails (RFC 9457).
/// Outros erros seguem para o tratamento padrão (500, sem detalhes internos).
/// </summary>
public sealed class TratadorDeErros(IProblemDetailsService problemas, ILogger<TratadorDeErros> log)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken cancelamento)
    {
        var (status, titulo) = erro switch
        {
            ArquivoRecusadoException => (StatusCodes.Status422UnprocessableEntity, "Arquivo recusado pelo motor"),
            MotorIndisponivelException => (StatusCodes.Status503ServiceUnavailable, "Motor de conciliação indisponível"),
            AssistenteIndisponivelException => (StatusCodes.Status503ServiceUnavailable, "Assistente de IA indisponível"),
            FilaIndisponivelException => (StatusCodes.Status503ServiceUnavailable, "Fila de processamento indisponível"),
            _ => (0, string.Empty),
        };
        if (status == 0)
        {
            return false;
        }

        log.LogWarning(erro, "{Titulo}: {Detalhe}", titulo, erro.Message);
        http.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = erro,
            ProblemDetails = new ProblemDetails { Status = status, Title = titulo, Detail = erro.Message },
        });
    }
}
