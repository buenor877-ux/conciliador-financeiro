using Conciliador.Api.Dominio;
using Conciliador.Api.Seguranca;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Conciliador.Api.Tests.Unidade;

public class GeradorDeTokenTests
{
    private static readonly string Chave = new('k', 48);

    [Fact]
    public void Token_leva_id_email_nome_perfil_e_validade_de_60_minutos()
    {
        var agora = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var gerador = new GeradorDeToken(
            Options.Create(new OpcoesJwt { Chave = Chave }), new Integracao.RelogioParado(agora));
        var usuario = new Usuario { Nome = "Ana", Email = "ana@teste.local" };

        var emitido = gerador.Gerar(usuario, Perfis.Analista);
        var token = new JsonWebToken(emitido.Token);

        Assert.Equal(usuario.Id.ToString(), token.Subject);
        Assert.Equal("ana@teste.local", token.GetClaim("email").Value);
        Assert.Equal("Ana", token.GetClaim("name").Value);
        Assert.Equal(Perfis.Analista, token.GetClaim("role").Value);
        Assert.Equal("HS256", token.Alg);
        Assert.Equal(agora.AddMinutes(60), emitido.ExpiraEm);
        Assert.Equal(agora.AddMinutes(60).UtcDateTime, token.ValidTo);
    }

    [Theory]
    [InlineData("curta", 60, false)]
    [InlineData(null, 0, false)]
    [InlineData(null, 1441, false)]
    [InlineData(null, 60, true)]
    public void Configuracao_exige_chave_de_32_bytes_e_validade_razoavel(string? chave, int minutos, bool valida)
    {
        var opcoes = new OpcoesJwt { Chave = chave ?? Chave, MinutosDeValidade = minutos };

        Assert.Equal(valida, OpcoesJwt.EhValida(opcoes));
    }
}
