using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Conciliador.Tela.Cliente;

/// <summary>Quem guarda o token do usuário logado. Na tela é a sessão; no teste, um valor fixo.</summary>
public interface IFornecedorDeToken
{
    string? Token { get; }
}

/// <summary>Tudo o que a tela pede à API. A interface deixa os testes da tela usarem uma API falsa.</summary>
public interface IClienteDaApi
{
    Task<Sessao> EntrarAsync(string email, string senha, CancellationToken cancelamento = default);
    Task<Eu> EuAsync(CancellationToken cancelamento = default);
    Task TrocarSenhaAsync(string senhaAtual, string novaSenha, CancellationToken cancelamento = default);

    Task<IReadOnlyList<Empresa>> EmpresasAsync(CancellationToken cancelamento = default);
    Task<Empresa> EmpresaAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task<Empresa> CriarEmpresaAsync(string nome, string cnpj, CancellationToken cancelamento = default);

    Task<IReadOnlyList<Conta>> ContasAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task<Conta> CriarContaAsync(Guid empresaId, NovaConta conta, CancellationToken cancelamento = default);

    Task<IReadOnlyList<Importacao>> ImportacoesAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task<Importacao> ImportacaoAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);

    Task<Importacao> ImportarAsync(
        Guid empresaId,
        Guid contaId,
        ArquivoParaEnvio extrato,
        ArquivoParaEnvio lancamentos,
        int diasTolerancia,
        decimal similaridadeMinima,
        CancellationToken cancelamento = default);

    Task<IReadOnlyList<Par>> ParesAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);
    Task<IReadOnlyList<Pendencia>> PendenciasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);
    Task<IReadOnlyList<Alerta>> AlertasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);

    Task<ExplicacaoDaIa> ExplicarAlertaAsync(Guid empresaId, Guid importacaoId, Guid alertaId, CancellationToken cancelamento = default);

    Task ConfirmarAsync(Guid empresaId, Guid importacaoId, Guid parId, CancellationToken cancelamento = default);
    Task<ConfirmacaoEmLote> ConfirmarTodasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);
    Task<IReadOnlyList<RelatorioDiario>> RelatoriosAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task DesfazerAsync(Guid empresaId, Guid importacaoId, Guid parId, CancellationToken cancelamento = default);
    Task<Par> ConciliarAMaoAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid lancamentoId, CancellationToken cancelamento = default);

    Task<IReadOnlyList<string>> MesesDoFechamentoAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task<FechamentoDoMes> FechamentoAsync(Guid empresaId, string mes, CancellationToken cancelamento = default);

    /// <summary>formato: "excel" ou "pdf".</summary>
    Task<byte[]> BaixarFechamentoAsync(
        Guid empresaId, string mes, string formato, CancellationToken cancelamento = default);

    Task<LinkDoPainel> PainelAsync(Guid empresaId, CancellationToken cancelamento = default);

    Task<IReadOnlyList<Categoria>> CategoriasAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task<Categoria> CriarCategoriaAsync(Guid empresaId, string nome, CancellationToken cancelamento = default);
    Task<IReadOnlyList<Regra>> RegrasAsync(Guid empresaId, CancellationToken cancelamento = default);
    Task<Regra> CriarRegraAsync(Guid empresaId, string texto, Guid categoriaId, CancellationToken cancelamento = default);
    Task RemoverRegraAsync(Guid empresaId, Guid regraId, CancellationToken cancelamento = default);

    Task<IReadOnlyList<MovimentoCategorizado>> MovimentosAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);
    Task<ResultadoDaCategorizacao> CategorizarAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default);
    Task<ResultadoDaCategorizacao> DefinirCategoriaAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid categoriaId, CancellationToken cancelamento = default);
    Task<ResultadoDaCategorizacao> LimparCategoriaAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, CancellationToken cancelamento = default);
}

/// <summary>
/// Erro devolvido pela API no padrão ProblemDetails. Status 401 = a sessão acabou (a tela volta ao login).
/// </summary>
public sealed class ErroDaApi(HttpStatusCode status, string titulo, IReadOnlyDictionary<string, string[]> erros)
    : Exception(titulo)
{
    public HttpStatusCode Status { get; } = status;
    public string Titulo { get; } = titulo;

    /// <summary>Erros por campo (validação). Vazio nos outros casos.</summary>
    public IReadOnlyDictionary<string, string[]> Erros { get; } = erros;

    public bool SessaoAcabou => Status == HttpStatusCode.Unauthorized;

    /// <summary>Título e erros dos campos juntos, prontos para mostrar na tela.</summary>
    public string ParaMostrar() =>
        Erros.Count == 0 ? Titulo : string.Join(" ", Erros.Values.SelectMany(e => e));
}

/// <summary>Chamadas HTTP à API do Conciliador, já com o token do usuário logado.</summary>
public sealed class ClienteDaApi(HttpClient http, IFornecedorDeToken fornecedor) : IClienteDaApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public Task<Sessao> EntrarAsync(string email, string senha, CancellationToken cancelamento = default) =>
        Enviar<Sessao>(HttpMethod.Post, "auth/login", JsonContent.Create(new { email, senha }, options: Json), cancelamento);

    public Task<Eu> EuAsync(CancellationToken cancelamento = default) =>
        Enviar<Eu>(HttpMethod.Get, "auth/eu", null, cancelamento);

    public Task TrocarSenhaAsync(string senhaAtual, string novaSenha, CancellationToken cancelamento = default) =>
        Enviar(HttpMethod.Post, "auth/senha", JsonContent.Create(new { senhaAtual, novaSenha }, options: Json), cancelamento);

    public async Task<IReadOnlyList<Empresa>> EmpresasAsync(CancellationToken cancelamento = default) =>
        await Enviar<List<Empresa>>(HttpMethod.Get, "empresas", null, cancelamento);

    public Task<Empresa> EmpresaAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        Enviar<Empresa>(HttpMethod.Get, $"empresas/{empresaId}", null, cancelamento);

    public Task<Empresa> CriarEmpresaAsync(string nome, string cnpj, CancellationToken cancelamento = default) =>
        Enviar<Empresa>(HttpMethod.Post, "empresas", JsonContent.Create(new { nome, cnpj }, options: Json), cancelamento);

    public async Task<IReadOnlyList<Conta>> ContasAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Enviar<List<Conta>>(HttpMethod.Get, $"empresas/{empresaId}/contas", null, cancelamento);

    public Task<Conta> CriarContaAsync(Guid empresaId, NovaConta conta, CancellationToken cancelamento = default) =>
        Enviar<Conta>(HttpMethod.Post, $"empresas/{empresaId}/contas", JsonContent.Create(conta, options: Json), cancelamento);

    public async Task<IReadOnlyList<Importacao>> ImportacoesAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Enviar<List<Importacao>>(HttpMethod.Get, $"empresas/{empresaId}/importacoes", null, cancelamento);

    public Task<Importacao> ImportacaoAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        Enviar<Importacao>(HttpMethod.Get, $"empresas/{empresaId}/importacoes/{importacaoId}", null, cancelamento);

    public Task<Importacao> ImportarAsync(
        Guid empresaId,
        Guid contaId,
        ArquivoParaEnvio extrato,
        ArquivoParaEnvio lancamentos,
        int diasTolerancia,
        decimal similaridadeMinima,
        CancellationToken cancelamento = default)
    {
        var formulario = new MultipartFormDataContent
        {
            { Arquivo(extrato), "Extrato", extrato.Nome },
            { Arquivo(lancamentos), "Lancamentos", lancamentos.Nome },
            { new StringContent(diasTolerancia.ToString(System.Globalization.CultureInfo.InvariantCulture)), "DiasTolerancia" },
            { new StringContent(similaridadeMinima.ToString(System.Globalization.CultureInfo.InvariantCulture)), "SimilaridadeMinima" },
        };
        return Enviar<Importacao>(
            HttpMethod.Post, $"empresas/{empresaId}/contas/{contaId}/importacoes", formulario, cancelamento);
    }

    public async Task<IReadOnlyList<Par>> ParesAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Enviar<List<Par>>(HttpMethod.Get, $"{Rota(empresaId, importacaoId)}/conciliacoes", null, cancelamento);

    public async Task<IReadOnlyList<Pendencia>> PendenciasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Enviar<List<Pendencia>>(HttpMethod.Get, $"{Rota(empresaId, importacaoId)}/pendencias", null, cancelamento);

    public async Task<IReadOnlyList<Alerta>> AlertasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Enviar<List<Alerta>>(HttpMethod.Get, $"{Rota(empresaId, importacaoId)}/alertas", null, cancelamento);

    public Task<ExplicacaoDaIa> ExplicarAlertaAsync(
        Guid empresaId, Guid importacaoId, Guid alertaId, CancellationToken cancelamento = default) =>
        Enviar<ExplicacaoDaIa>(HttpMethod.Post, $"{Rota(empresaId, importacaoId)}/alertas/{alertaId}/explicacao", null, cancelamento);

    public Task ConfirmarAsync(Guid empresaId, Guid importacaoId, Guid parId, CancellationToken cancelamento = default) =>
        Enviar(HttpMethod.Post, $"{Rota(empresaId, importacaoId)}/conciliacoes/{parId}/confirmar", null, cancelamento);

    public Task<ConfirmacaoEmLote> ConfirmarTodasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        Enviar<ConfirmacaoEmLote>(HttpMethod.Post, $"{Rota(empresaId, importacaoId)}/conciliacoes/confirmar-todas", null, cancelamento);

    public async Task<IReadOnlyList<RelatorioDiario>> RelatoriosAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Enviar<List<RelatorioDiario>>(HttpMethod.Get, $"empresas/{empresaId}/relatorios-diarios", null, cancelamento);

    public Task DesfazerAsync(Guid empresaId, Guid importacaoId, Guid parId, CancellationToken cancelamento = default) =>
        Enviar(HttpMethod.Delete, $"{Rota(empresaId, importacaoId)}/conciliacoes/{parId}", null, cancelamento);

    public Task<Par> ConciliarAMaoAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid lancamentoId, CancellationToken cancelamento = default) =>
        Enviar<Par>(
            HttpMethod.Post,
            $"{Rota(empresaId, importacaoId)}/conciliacoes",
            JsonContent.Create(new { movimentoId, lancamentoId }, options: Json),
            cancelamento);

    public async Task<IReadOnlyList<string>> MesesDoFechamentoAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Enviar<List<string>>(HttpMethod.Get, $"empresas/{empresaId}/fechamentos", null, cancelamento);

    public Task<FechamentoDoMes> FechamentoAsync(Guid empresaId, string mes, CancellationToken cancelamento = default) =>
        Enviar<FechamentoDoMes>(
            HttpMethod.Get, $"empresas/{empresaId}/fechamentos/resumo?mes={Uri.EscapeDataString(mes)}", null, cancelamento);

    public async Task<byte[]> BaixarFechamentoAsync(
        Guid empresaId, string mes, string formato, CancellationToken cancelamento = default)
    {
        using var resposta = await Chamar(
            HttpMethod.Get, $"empresas/{empresaId}/fechamentos/{formato}?mes={Uri.EscapeDataString(mes)}", null, cancelamento);
        return await resposta.Content.ReadAsByteArrayAsync(cancelamento);
    }

    public Task<LinkDoPainel> PainelAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        Enviar<LinkDoPainel>(HttpMethod.Get, $"empresas/{empresaId}/painel", null, cancelamento);

    public async Task<IReadOnlyList<Categoria>> CategoriasAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Enviar<List<Categoria>>(HttpMethod.Get, $"empresas/{empresaId}/categorias", null, cancelamento);

    public Task<Categoria> CriarCategoriaAsync(Guid empresaId, string nome, CancellationToken cancelamento = default) =>
        Enviar<Categoria>(
            HttpMethod.Post, $"empresas/{empresaId}/categorias", JsonContent.Create(new { nome }, options: Json), cancelamento);

    public async Task<IReadOnlyList<Regra>> RegrasAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Enviar<List<Regra>>(HttpMethod.Get, $"empresas/{empresaId}/regras", null, cancelamento);

    public Task<Regra> CriarRegraAsync(Guid empresaId, string texto, Guid categoriaId, CancellationToken cancelamento = default) =>
        Enviar<Regra>(
            HttpMethod.Post,
            $"empresas/{empresaId}/regras",
            JsonContent.Create(new { texto, categoriaId }, options: Json),
            cancelamento);

    public Task RemoverRegraAsync(Guid empresaId, Guid regraId, CancellationToken cancelamento = default) =>
        Enviar(HttpMethod.Delete, $"empresas/{empresaId}/regras/{regraId}", null, cancelamento);

    public async Task<IReadOnlyList<MovimentoCategorizado>> MovimentosAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Enviar<List<MovimentoCategorizado>>(
            HttpMethod.Get, $"{Rota(empresaId, importacaoId)}/movimentos", null, cancelamento);

    public Task<ResultadoDaCategorizacao> CategorizarAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        Enviar<ResultadoDaCategorizacao>(HttpMethod.Post, $"{Rota(empresaId, importacaoId)}/categorizar", null, cancelamento);

    public Task<ResultadoDaCategorizacao> DefinirCategoriaAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid categoriaId, CancellationToken cancelamento = default) =>
        Enviar<ResultadoDaCategorizacao>(
            HttpMethod.Put,
            $"{Rota(empresaId, importacaoId)}/movimentos/{movimentoId}/categoria",
            JsonContent.Create(new { categoriaId }, options: Json),
            cancelamento);

    public Task<ResultadoDaCategorizacao> LimparCategoriaAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, CancellationToken cancelamento = default) =>
        Enviar<ResultadoDaCategorizacao>(
            HttpMethod.Delete, $"{Rota(empresaId, importacaoId)}/movimentos/{movimentoId}/categoria", null, cancelamento);

    private static string Rota(Guid empresaId, Guid importacaoId) => $"empresas/{empresaId}/importacoes/{importacaoId}";

    private static StreamContent Arquivo(ArquivoParaEnvio arquivo)
    {
        var conteudo = new StreamContent(arquivo.Conteudo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return conteudo;
    }

    private async Task<T> Enviar<T>(HttpMethod metodo, string rota, HttpContent? corpo, CancellationToken cancelamento)
    {
        using var resposta = await Chamar(metodo, rota, corpo, cancelamento);
        return (await resposta.Content.ReadFromJsonAsync<T>(Json, cancelamento))
               ?? throw new ErroDaApi(resposta.StatusCode, "A API respondeu sem conteúdo.", new Dictionary<string, string[]>());
    }

    private async Task Enviar(HttpMethod metodo, string rota, HttpContent? corpo, CancellationToken cancelamento)
    {
        using var resposta = await Chamar(metodo, rota, corpo, cancelamento);
    }

    private async Task<HttpResponseMessage> Chamar(
        HttpMethod metodo, string rota, HttpContent? corpo, CancellationToken cancelamento)
    {
        using var pedido = new HttpRequestMessage(metodo, rota) { Content = corpo };
        if (fornecedor.Token is { Length: > 0 } token)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var resposta = await http.SendAsync(pedido, cancelamento);
        if (resposta.IsSuccessStatusCode)
        {
            return resposta;
        }

        using (resposta)
        {
            throw await LerErro(resposta, cancelamento);
        }
    }

    /// <summary>Lê o ProblemDetails da resposta. Se não vier JSON, usa um texto padrão para o código.</summary>
    private static async Task<ErroDaApi> LerErro(HttpResponseMessage resposta, CancellationToken cancelamento)
    {
        var erros = new Dictionary<string, string[]>();
        string? titulo = null;
        try
        {
            using var json = await JsonDocument.ParseAsync(
                await resposta.Content.ReadAsStreamAsync(cancelamento), cancellationToken: cancelamento);
            var raiz = json.RootElement;
            if (raiz.ValueKind == JsonValueKind.Object)
            {
                titulo = raiz.TryGetProperty("title", out var t) ? t.GetString() : null;
                if (raiz.TryGetProperty("detail", out var d) && d.GetString() is { Length: > 0 } detalhe)
                {
                    titulo = $"{titulo} {detalhe}".Trim();
                }

                if (raiz.TryGetProperty("errors", out var lista) && lista.ValueKind == JsonValueKind.Object)
                {
                    foreach (var campo in lista.EnumerateObject())
                    {
                        erros[campo.Name] = campo.Value.EnumerateArray().Select(e => e.GetString() ?? "").ToArray();
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Resposta sem JSON (ex.: 401 do JwtBearer): fica o texto padrão abaixo.
        }

        return new ErroDaApi(resposta.StatusCode, titulo ?? TextoPadrao(resposta.StatusCode), erros);
    }

    private static string TextoPadrao(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => "Sua sessão acabou. Entre de novo.",
        HttpStatusCode.Forbidden => "Seu perfil não permite esta ação.",
        HttpStatusCode.NotFound => "Não encontrado.",
        HttpStatusCode.ServiceUnavailable => "O motor de conciliação está fora do ar. Tente daqui a pouco.",
        _ => $"Erro {(int)status} na API.",
    };
}
