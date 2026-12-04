using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Conciliador.Api.Motor;

public interface IClienteMotor
{
    Task<RespostaMotor> ConciliarAsync(
        ArquivoEnviado extrato,
        ArquivoEnviado lancamentos,
        ParametrosConciliacao parametros,
        CancellationToken cancelamento);
}

/// <summary>
/// Conversa com o motor Python por HTTP (ADR 0004). O endereço vem da
/// configuração "Motor:Url" e o HttpClient é criado pela fábrica do ASP.NET.
/// </summary>
public sealed class ClienteMotor(HttpClient http) : IClienteMotor
{
    internal static readonly JsonSerializerOptions OpcoesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public async Task<RespostaMotor> ConciliarAsync(
        ArquivoEnviado extrato,
        ArquivoEnviado lancamentos,
        ParametrosConciliacao parametros,
        CancellationToken cancelamento)
    {
        using var formulario = new MultipartFormDataContent
        {
            { Arquivo(extrato), "extrato", extrato.Nome },
            { Arquivo(lancamentos), "lancamentos", lancamentos.Nome },
        };
        var similaridade = parametros.SimilaridadeMinima.ToString(CultureInfo.InvariantCulture);
        var endereco =
            $"conciliar?dias_tolerancia={parametros.DiasTolerancia}&similaridade_minima={similaridade}";

        HttpResponseMessage resposta;
        try
        {
            resposta = await http.PostAsync(endereco, formulario, cancelamento);
        }
        catch (HttpRequestException erro)
        {
            throw new MotorIndisponivelException("Não foi possível falar com o motor.", erro);
        }
        catch (TaskCanceledException erro) when (!cancelamento.IsCancellationRequested)
        {
            throw new MotorIndisponivelException("O motor demorou demais para responder.", erro);
        }

        using (resposta)
        {
            if (resposta.StatusCode is HttpStatusCode.UnprocessableEntity
                or HttpStatusCode.RequestEntityTooLarge)
            {
                throw new ArquivoRecusadoException(await LerDetalhe(resposta, cancelamento));
            }

            if (!resposta.IsSuccessStatusCode)
            {
                throw new MotorIndisponivelException(
                    $"O motor respondeu {(int)resposta.StatusCode}.");
            }

            return await resposta.Content.ReadFromJsonAsync<RespostaMotor>(OpcoesJson, cancelamento)
                ?? throw new MotorIndisponivelException("O motor devolveu uma resposta vazia.");
        }
    }

    private static ByteArrayContent Arquivo(ArquivoEnviado arquivo)
    {
        var conteudo = new ByteArrayContent(arquivo.Conteudo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return conteudo;
    }

    /// <summary>O FastAPI manda {"detail": "texto"} ou {"detail": [lista de erros]}.</summary>
    private static async Task<string> LerDetalhe(HttpResponseMessage resposta, CancellationToken cancelamento)
    {
        var texto = await resposta.Content.ReadAsStringAsync(cancelamento);
        try
        {
            using var json = JsonDocument.Parse(texto);
            if (json.RootElement.TryGetProperty("detail", out var detalhe))
            {
                return detalhe.ValueKind == JsonValueKind.String ? detalhe.GetString()! : detalhe.GetRawText();
            }
        }
        catch (JsonException)
        {
            // corpo não é JSON: devolve o texto como veio
        }

        return texto;
    }
}
