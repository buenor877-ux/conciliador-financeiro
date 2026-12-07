using System.Net.Http.Headers;
using System.Net.Http.Json;
using Conciliador.Api.Contratos;

namespace Conciliador.Api.Tests.Apoio;

/// <summary>Atalhos para criar dados de teste pela própria API.</summary>
public static class DadosDeTeste
{
    /// <summary>Gera um CNPJ válido e diferente a cada chamada (12 dígitos aleatórios + 2 verificadores).</summary>
    public static string NovoCnpj()
    {
        var numeros = Enumerable.Range(0, 12).Select(_ => Random.Shared.Next(10)).ToList();
        numeros.Add(Verificador(numeros, [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]));
        numeros.Add(Verificador(numeros, [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]));
        return string.Concat(numeros);
    }

    /// <summary>
    /// Senha forte e diferente a cada chamada (maiúscula, minúscula e número, 35 caracteres).
    /// Gerada na hora para não deixar senha fixa escrita no código.
    /// </summary>
    public static string SenhaForte() => $"Sx{Guid.NewGuid():N}1";

    private static int Verificador(List<int> numeros, int[] pesos)
    {
        var resto = pesos.Select((peso, i) => peso * numeros[i]).Sum() % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    public static async Task<EmpresaResposta> CriarEmpresa(this HttpClient cliente)
    {
        var resposta = await cliente.PostAsJsonAsync("/empresas", new NovaEmpresa("Empresa Teste Ltda", NovoCnpj()));
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<EmpresaResposta>(Json.Opcoes))!;
    }

    public static async Task<ContaResposta> CriarConta(this HttpClient cliente, Guid empresaId, string numero = "56789-0")
    {
        var resposta = await cliente.PostAsJsonAsync(
            $"/empresas/{empresaId}/contas", new NovaConta("341", "1234", numero, "Conta movimento"));
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ContaResposta>(Json.Opcoes))!;
    }

    /// <summary>Monta o formulário multipart de uma importação.</summary>
    public static MultipartFormDataContent Formulario(
        string nomeExtrato = "extrato.ofx",
        string conteudoExtrato = "OFX de teste",
        string nomeLancamentos = "lancamentos.csv",
        string conteudoLancamentos = "data;descricao;valor")
    {
        var formulario = new MultipartFormDataContent();
        if (nomeExtrato != "")
        {
            formulario.Add(Arquivo(conteudoExtrato), "Extrato", nomeExtrato);
        }

        if (nomeLancamentos != "")
        {
            formulario.Add(Arquivo(conteudoLancamentos), "Lancamentos", nomeLancamentos);
        }

        return formulario;
    }

    private static ByteArrayContent Arquivo(string texto)
    {
        var conteudo = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(texto));
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return conteudo;
    }
}

public static class Json
{
    public static readonly System.Text.Json.JsonSerializerOptions Opcoes = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}
