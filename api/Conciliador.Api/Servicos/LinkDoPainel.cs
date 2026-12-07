using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Conciliador.Api.Servicos;

/// <summary>Seção "Metabase" da configuração. Sem ela, a tela só não mostra os painéis.</summary>
public sealed class OpcoesDoMetabase
{
    /// <summary>Endereço do Metabase visto pelo navegador (ex.: http://localhost:3000).</summary>
    public string? UrlPublica { get; set; }

    /// <summary>Segredo que o Metabase usa para conferir os links (o mesmo MB_EMBEDDING_SECRET_KEY).</summary>
    public string? ChaveDeEmbed { get; set; }

    /// <summary>Arquivo escrito pelo configurador do Metabase com o número do painel.</summary>
    public string? ArquivoDoPainel { get; set; }
}

/// <summary>
/// Monta o link assinado do painel de uma empresa (RF12). A empresa vai dentro do token,
/// assinado aqui no servidor: quem está no navegador não consegue trocar por outra.
/// </summary>
public sealed class LinkDoPainel(IOptions<OpcoesDoMetabase> opcoes, TimeProvider relogio)
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(30);

    public string? Para(Guid empresaId)
    {
        var o = opcoes.Value;
        if (string.IsNullOrWhiteSpace(o.UrlPublica) || (o.ChaveDeEmbed?.Length ?? 0) < 32
            || NumeroDoPainel(o.ArquivoDoPainel) is not { } painel)
        {
            return null;
        }

        var conteudo = JsonSerializer.Serialize(new
        {
            resource = new { dashboard = painel },
            @params = new { empresa = empresaId.ToString() },
            exp = relogio.GetUtcNow().Add(Validade).ToUnixTimeSeconds(),
        });
        var chave = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.ChaveDeEmbed!)), SecurityAlgorithms.HmacSha256);
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(conteudo, chave);
        return $"{o.UrlPublica.TrimEnd('/')}/embed/dashboard/{token}#bordered=false&titled=false";
    }

    private static int? NumeroDoPainel(string? arquivo)
    {
        if (string.IsNullOrWhiteSpace(arquivo) || !File.Exists(arquivo))
        {
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(arquivo));
            return json.RootElement.TryGetProperty("painel", out var numero) && numero.TryGetInt32(out var painel)
                ? painel
                : null;
        }
        catch (JsonException)
        {
            return null; // o configurador ainda está escrevendo
        }
    }
}
