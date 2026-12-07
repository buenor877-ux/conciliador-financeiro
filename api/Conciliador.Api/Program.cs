using System.Text.Json.Serialization;
using Conciliador.Api.Agendamento;
using Conciliador.Api.Dados;
using Conciliador.Api.Erros;
using Conciliador.Api.Fila;
using Conciliador.Api.Motor;
using Conciliador.Api.Seguranca;
using Conciliador.Api.Servicos;
using Conciliador.Api.Validacao;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Npgsql;
using QuestPDF.Infrastructure;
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
builder.Services.AddScoped<ConsultasDeFechamento>();
builder.Services.AddScoped<ServicoDeFechamento>();

// Painéis do Metabase dentro da tela (RF12, ADR 0026).
builder.Services.Configure<OpcoesDoMetabase>(builder.Configuration.GetSection("Metabase"));
builder.Services.AddSingleton<LinkDoPainel>();

// PDF do fechamento. Licença Community do QuestPDF: gratuita para pessoas, projetos de código aberto
// e organizações com até US$ 1 milhão de receita por ano (ADR 0027). Acima disso, é preciso licença paga.
QuestPDF.Settings.License = LicenseType.Community;

// Motor Python por HTTP (ADR 0004).
builder.Services.AddHttpClient<IClienteMotor, ClienteMotor>(cliente =>
{
    var url = builder.Configuration["Motor:Url"] ?? "http://localhost:8000/";
    cliente.BaseAddress = new Uri(url.EndsWith('/') ? url : url + "/");
    cliente.Timeout = TimeSpan.FromMinutes(2);
});
builder.Services.AddScoped<ServicoDeImportacao>();
builder.Services.AddScoped<ServicoDeCategorizacao>();
builder.Services.AddSingleton(TimeProvider.System);

// Fila das importações grandes (RabbitMQ, ADR 0023) e tarefas agendadas (Hangfire, ADR 0024).
builder.Services.AddFila(builder.Configuration);
builder.Services.AddAgendamento(builder.Configuration);

// Segurança (Marco 4): login com Identity, token JWT, perfis e acesso por empresa.
builder.Services.AddSeguranca(builder.Configuration);

// Validação com FluentValidation, aplicada por um filtro em todos os controllers.
// Ordem dos filtros: primeiro o de empresa (quem não tem acesso para aqui), depois a validação.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped<FiltroDeValidacao>();
builder.Services.AddControllers(opcoes =>
    {
        opcoes.Filters.AddService<FiltroDeEmpresa>();
        opcoes.Filters.AddService<FiltroDeValidacao>();
    })
    .AddJsonOptions(opcoes => opcoes.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Erros no padrão ProblemDetails.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();

// Documentação interativa (RNF09): OpenAPI + Scalar em /scalar.
builder.Services.AddOpenApi(opcoes => opcoes.AddDocumentTransformer((documento, _, _) =>
{
    documento.Info.Title = "Conciliador Financeiro — API";
    documento.Info.Description =
        "Cadastro de empresas e contas, importação de arquivos e resultado da conciliação. "
        + "Entre em POST /auth/login e use o token no botão Authorize (Bearer).";

    // Ensina a documentação que as rotas pedem "Authorization: Bearer <token>".
    documento.Components ??= new OpenApiComponents();
    documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    documento.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token recebido em POST /auth/login.",
    };
    documento.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", documento)] = [] }];
    return Task.CompletedTask;
}));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Banco:AplicarMigrationsAoIniciar"))
{
    await using var escopo = app.Services.CreateAsyncScope();
    await escopo.ServiceProvider.GetRequiredService<ConciliadorDbContext>().Database.MigrateAsync();
}

await app.Services.InicializarSegurancaAsync();
app.AgendarTarefas();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await app.RunAsync();
