using System.Security.Claims;
using System.Text;
using Conciliador.Api.Dominio;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Conciliador.Api.Seguranca;

/// <summary>
/// Configuração do token (seção "Jwt"). A chave NUNCA fica no appsettings:
/// vem da variável de ambiente Jwt__Chave (JWT_CHAVE no .env).
/// </summary>
public sealed class OpcoesJwt
{
    public const string Secao = "Jwt";

    /// <summary>Segredo que assina o token (HMAC-SHA256). Mínimo de 32 bytes.</summary>
    public string Chave { get; set; } = string.Empty;

    /// <summary>Quem emitiu o token (esta API).</summary>
    public string Emissor { get; set; } = "conciliador-api";

    /// <summary>Para quem o token serve (o sistema Conciliador).</summary>
    public string Publico { get; set; } = "conciliador";

    /// <summary>Tempo de vida do token. Depois disso a pessoa entra de novo.</summary>
    public int MinutosDeValidade { get; set; } = 60;

    public SymmetricSecurityKey ChaveDeAssinatura() => new(Encoding.UTF8.GetBytes(Chave));

    /// <summary>Confere a configuração ao subir a API: chave curta ou validade absurda impedem a partida.</summary>
    public static bool EhValida(OpcoesJwt opcoes) =>
        Encoding.UTF8.GetByteCount(opcoes.Chave) >= 32
        && opcoes.MinutosDeValidade is >= 1 and <= 1440
        && !string.IsNullOrWhiteSpace(opcoes.Emissor)
        && !string.IsNullOrWhiteSpace(opcoes.Publico);
}

/// <summary>Token pronto para devolver no login.</summary>
public sealed record TokenEmitido(string Token, DateTimeOffset ExpiraEm);

/// <summary>Cria o JWT assinado com as informações mínimas da pessoa: id, e-mail, nome e perfil.</summary>
public sealed class GeradorDeToken(IOptions<OpcoesJwt> opcoes, TimeProvider relogio)
{
    private readonly JsonWebTokenHandler _manipulador = new() { SetDefaultTimesOnTokenCreation = false };

    public TokenEmitido Gerar(Usuario usuario, string perfil)
    {
        var config = opcoes.Value;
        var agora = relogio.GetUtcNow();
        var expiraEm = agora.AddMinutes(config.MinutosDeValidade);

        var descricao = new SecurityTokenDescriptor
        {
            Issuer = config.Emissor,
            Audience = config.Publico,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = expiraEm.UtcDateTime,
            SigningCredentials = new SigningCredentials(config.ChaveDeAssinatura(), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Name, usuario.Nome),
                new Claim(Reivindicacoes.Perfil, perfil),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
        };

        // O token sai sem os milissegundos (o JWT guarda segundos inteiros).
        var expiraSemFracao = DateTimeOffset.FromUnixTimeSeconds(expiraEm.ToUnixTimeSeconds());
        return new TokenEmitido(_manipulador.CreateToken(descricao), expiraSemFracao);
    }
}

/// <summary>Nomes curtos das informações (claims) que vão dentro do token.</summary>
public static class Reivindicacoes
{
    public const string Id = JwtRegisteredClaimNames.Sub;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Nome = JwtRegisteredClaimNames.Name;
    public const string Perfil = "role";
}

/// <summary>Atalhos para ler o usuário logado dentro dos controllers.</summary>
public static class UsuarioLogado
{
    public static Guid? Id(this ClaimsPrincipal usuario) =>
        Guid.TryParse(usuario.FindFirstValue(Reivindicacoes.Id), out var id) ? id : null;

    public static string? Email(this ClaimsPrincipal usuario) => usuario.FindFirstValue(Reivindicacoes.Email);

    public static bool EhAdministrador(this ClaimsPrincipal usuario) => usuario.IsInRole(Perfis.Administrador);
}
