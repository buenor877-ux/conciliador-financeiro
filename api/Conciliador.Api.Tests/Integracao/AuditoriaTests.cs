using System.Net.Http.Json;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Tests.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>Trilha de auditoria (RF14): registra quem fez o quê, e ninguém consegue apagar.</summary>
[Collection("api")]
public class AuditoriaTests(FabricaDaApi fabrica)
{
    private readonly HttpClient _admin = fabrica.ClienteAdmin();

    [Fact]
    public async Task Acoes_ficam_registradas_com_quem_fez()
    {
        var empresa = await _admin.CriarEmpresa();
        var analista = await fabrica.NovoUsuarioAsync(Perfis.Analista, empresa.Id);
        var conta = await analista.Cliente.CriarConta(empresa.Id);

        var registros = await Ler($"/auditoria?empresa={empresa.Id}");

        Assert.Contains(registros, r => r.Acao == AcoesDeAuditoria.EmpresaCriada
                                        && r.UsuarioEmail == FabricaDaApi.EmailAdmin);
        Assert.Contains(registros, r => r.Acao == AcoesDeAuditoria.AcessoConcedido && r.EntidadeId == analista.Id);
        var criacao = Assert.Single(registros, r => r.Acao == AcoesDeAuditoria.ContaCriada);
        Assert.Equal(analista.Email, criacao.UsuarioEmail);
        Assert.Equal(analista.Id, criacao.UsuarioId);
        Assert.Equal(conta.Id, criacao.EntidadeId);
    }

    [Fact]
    public async Task Login_errado_fica_registrado_com_o_motivo()
    {
        var email = $"tentativa-{Guid.NewGuid():N}@teste.local";
        await fabrica.TentarEntrarAsync(email, DadosDeTeste.SenhaForte());

        var registros = await Ler($"/auditoria?acao={AcoesDeAuditoria.LoginFalha}&limite=500");

        var falha = Assert.Single(registros, r => r.UsuarioEmail == email);
        Assert.Equal("e-mail não cadastrado", falha.Detalhes);
    }

    [Theory]
    [InlineData("UPDATE auditoria SET acao = 'apagado'")]
    [InlineData("DELETE FROM auditoria")]
    [InlineData("TRUNCATE auditoria")]
    public async Task Banco_recusa_alterar_ou_apagar_a_auditoria(string comando)
    {
        await using var escopo = fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<ConciliadorDbContext>();
        Assert.True(await banco.Auditoria.AnyAsync());

        var erro = await Assert.ThrowsAsync<PostgresException>(() => banco.Database.ExecuteSqlRawAsync(comando));

        Assert.Contains("só aceita inclusão", erro.MessageText);
    }

    private async Task<List<AuditoriaLinha>> Ler(string rota) =>
        (await _admin.GetFromJsonAsync<List<AuditoriaLinha>>(rota, Json.Opcoes))!;
}
