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
/// </summary>
public sealed class FabricaDaApi : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .Build();

    public MotorFalso Motor { get; } = new();

    public Task InitializeAsync() => _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Conciliador", _postgres.GetConnectionString());
        builder.UseSetting("Banco:AplicarMigrationsAoIniciar", "true");
        builder.ConfigureTestServices(servicos => servicos.AddSingleton<IClienteMotor>(Motor));
    }
}

[CollectionDefinition("api")]
public sealed class ColecaoDaApi : ICollectionFixture<FabricaDaApi>;
