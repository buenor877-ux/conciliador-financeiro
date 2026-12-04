using System.Text.Json.Serialization;
using Conciliador.Api.Dados;
using Conciliador.Api.Erros;
using Conciliador.Api.Motor;
using Conciliador.Api.Servicos;
using Conciliador.Api.Validacao;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Logs estruturados (RNF08). A configuração fica na seção "Serilog" do appsettings.json.
builder.Services.AddSerilog((servicos, log) => log
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(servicos)
    .Enrich.FromLogContext());

// Banco: uma única fonte de conexões, usada pelo EF Core (gravar) e pelo Dapper (consultar).
builder.Services.AddSingleton(servicos =>
{
    var texto = servicos.GetRequiredService<IConfiguration>().GetConnectionString("Conciliador");
    if (string.IsNullOrWhiteSpace(texto))
    {
        throw new InvalidOperationException(
            "Defina ConnectionStrings:Conciliador (variável de ambiente ConnectionStrings__Conciliador).");
    }

    return NpgsqlDataSource.Create(texto);
});
builder.Services.AddDbContext<ConciliadorDbContext>((servicos, opcoes) => opcoes
    .UseNpgsql(servicos.GetRequiredService<NpgsqlDataSource>())
    .UseSnakeCaseNamingConvention());
builder.Services.AddScoped<ConsultasDeImportacao>();

// Motor Python por HTTP (ADR 0004).
builder.Services.AddHttpClient<IClienteMotor, ClienteMotor>(cliente =>
{
    var url = builder.Configuration["Motor:Url"] ?? "http://localhost:8000/";
    cliente.BaseAddress = new Uri(url.EndsWith('/') ? url : url + "/");
    cliente.Timeout = TimeSpan.FromMinutes(2);
});
builder.Services.AddScoped<ServicoDeImportacao>();
builder.Services.AddSingleton(TimeProvider.System);

// Validação com FluentValidation, aplicada por um filtro em todos os controllers.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped<FiltroDeValidacao>();
builder.Services.AddControllers(opcoes => opcoes.Filters.AddService<FiltroDeValidacao>())
    .AddJsonOptions(opcoes => opcoes.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Erros no padrão ProblemDetails.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();

// Documentação interativa (RNF09): OpenAPI + Scalar em /scalar.
builder.Services.AddOpenApi(opcoes => opcoes.AddDocumentTransformer((documento, _, _) =>
{
    documento.Info.Title = "Conciliador Financeiro — API";
    documento.Info.Description = "Cadastro de empresas e contas, importação de arquivos e resultado da conciliação.";
    return Task.CompletedTask;
}));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Banco:AplicarMigrationsAoIniciar"))
{
    await using var escopo = app.Services.CreateAsyncScope();
    await escopo.ServiceProvider.GetRequiredService<ConciliadorDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseAuthorization();
app.MapControllers();

await app.RunAsync();
