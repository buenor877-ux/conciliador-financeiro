using System.Text;
using Conciliador.Api.Servicos;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Conciliador.Api.Tests.Unidade;

/// <summary>RF12: o link do painel leva a empresa dentro de um token assinado (ADR 0026).</summary>
public sealed class LinkDoPainelTests : IDisposable
{
    private readonly string _chave = Convert.ToHexString(Guid.NewGuid().ToByteArray()) + Convert.ToHexString(Guid.NewGuid().ToByteArray());
    private readonly string _arquivo = Path.GetTempFileName();

    public LinkDoPainelTests() => File.WriteAllText(_arquivo, """{"painel": 7}""");

    public void Dispose() => File.Delete(_arquivo);

    [Fact]
    public async Task Leva_o_painel_e_a_empresa_num_token_assinado_que_vence()
    {
        var empresa = Guid.NewGuid();

        var endereco = Link().Para(empresa)!;

        Assert.StartsWith("http://localhost:3000/embed/dashboard/", endereco);
        Assert.EndsWith("#bordered=false&titled=false", endereco);
        var token = endereco.Split('/')[^1].Split('#')[0];
        var conferido = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_chave)),
            ValidateIssuer = false,
            ValidateAudience = false,
            RequireExpirationTime = true,
        });
        Assert.True(conferido.IsValid, conferido.Exception?.Message);
        var lido = new JsonWebToken(token);
        var conteudo = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(lido.EncodedPayload));
        Assert.Contains("\"resource\":{\"dashboard\":7}", conteudo);
        Assert.Contains($"\"params\":{{\"empresa\":\"{empresa}\"}}", conteudo);
        Assert.InRange(lido.ValidTo - DateTime.UtcNow, TimeSpan.FromMinutes(29), LinkDoPainel.Validade);
    }

    [Theory]
    [InlineData("", "chave-ok", "arquivo-ok")]
    [InlineData("url-ok", "curta", "arquivo-ok")]
    [InlineData("url-ok", "chave-ok", "nao-existe")]
    [InlineData("url-ok", "chave-ok", "estragado")]
    [InlineData("url-ok", "chave-ok", "sem-numero")]
    public void Sem_configuracao_completa_nao_ha_link(string url, string chave, string arquivo)
    {
        if (arquivo is "estragado" or "sem-numero")
        {
            File.WriteAllText(_arquivo, arquivo == "estragado" ? "{\"pain" : "{\"outro\": 1}");
        }

        var link = Link(
            url == "url-ok" ? "http://localhost:3000" : url,
            chave == "chave-ok" ? _chave : chave,
            arquivo == "nao-existe" ? _arquivo + ".nada" : _arquivo);

        Assert.Null(link.Para(Guid.NewGuid()));
    }

    private LinkDoPainel Link(string url = "http://localhost:3000/", string? chave = null, string? arquivo = null) =>
        new(
            Options.Create(new OpcoesDoMetabase
            {
                UrlPublica = url,
                ChaveDeEmbed = chave ?? _chave,
                ArquivoDoPainel = arquivo ?? _arquivo,
            }),
            TimeProvider.System);
}
