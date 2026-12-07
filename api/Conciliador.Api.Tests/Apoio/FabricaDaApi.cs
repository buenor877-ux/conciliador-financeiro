using System.Net.Http.Headers;
using System.Security.Cryptography;
using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Conciliador.Api.Tests.Apoio;

/// <summary>
/// Sobe um PostgreSQL de verdade num container (Testcontainers) e a API inteira em memória.
/// O motor Python é trocado por um motor falso, para o teste não depender dele.
/// Um único banco é compartilhado por todos os testes da coleção "api".
/// A chave do JWT e a senha do administrador são sorteadas a cada execução: nenhum segredo fica no código.
/// </summary>
public sealed class FabricaDaApi : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string EmailAdmin = "admin@teste.local";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .Build();

    private string _tokenAdmin = string.Empty;

    public MotorFalso Motor { get; } = new();

    /// <summary>Desligada por padrão: as importações são processadas na hora.</summary>
    public FilaFalsa Fila { get; } = new();

    /// <summary>Chave de assinatura do JWT usada nesta execução (os testes de token precisam dela).</summary>
    public string ChaveJwt { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public string SenhaAdmin { get; } = DadosDeTeste.SenhaForte();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _tokenAdmin = await this.EntrarAsync(EmailAdmin, SenhaAdmin);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Cliente já logado como o Administrador criado na partida da API.</summary>
    public HttpClient ClienteAdmin() => ClienteCom(_tokenAdmin);

    /// <summary>Cliente que manda o token informado em todas as requisições.</summary>
    public HttpClient ClienteCom(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Conciliador", _postgres.GetConnectionString());
        builder.UseSetting("Banco:AplicarMigrationsAoIniciar", "true");
        builder.UseSetting("Jwt:Chave", ChaveJwt);
        builder.UseSetting("Seguranca:AdminInicial:Email", EmailAdmin);
        builder.UseSetting("Seguranca:AdminInicial:Senha", SenhaAdmin);
        builder.ConfigureTestServices(servicos =>
        {
            servicos.AddSingleton<IClienteMotor>(Motor);
            servicos.AddSingleton<IFilaDeConciliacao>(Fila);
        });
    }
}

[CollectionDefinition("api")]
public sealed class ColecaoDaApi : ICollectionFixture<FabricaDaApi>;
