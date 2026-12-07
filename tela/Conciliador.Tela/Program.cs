using Conciliador.Tela.Acesso;
using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components;
using Conciliador.Tela.Components.Compartilhado;

var builder = WebApplication.CreateBuilder(args);

// Blazor com renderização no servidor (ADR 0022): a tela roda no servidor e conversa
// com o navegador por uma conexão aberta (SignalR). O token da API fica no servidor.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new OpcoesDoPainel(TimeSpan.FromSeconds(3)));
builder.Services.AddScoped<IArmazenamentoDaSessao, ArmazenamentoProtegido>();
builder.Services.AddScoped<SessaoDoUsuario>();
builder.Services.AddScoped<IFornecedorDeToken>(servicos => servicos.GetRequiredService<SessaoDoUsuario>());

// Cliente da API. Cada aba do navegador recebe o seu, com o token da sua sessão.
builder.Services.AddHttpClient<IClienteDaApi, ClienteDaApi>(cliente =>
{
    var url = builder.Configuration["Api:Url"] ?? "http://localhost:5100/";
    cliente.BaseAddress = new Uri(url.EndsWith('/') ? url : url + "/");
    cliente.Timeout = TimeSpan.FromMinutes(3);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/erro", createScopeForErrors: true);
    app.UseHsts();
}

// Cabeçalhos básicos de proteção: sem abrir a tela dentro de outro site e sem adivinhar tipo de arquivo.
app.Use(async (contexto, proximo) =>
{
    var cabecalhos = contexto.Response.Headers;
    cabecalhos.XContentTypeOptions = "nosniff";
    cabecalhos.XFrameOptions = "DENY";
    cabecalhos["Referrer-Policy"] = "no-referrer";
    await proximo();
});

app.UseStatusCodePagesWithReExecute("/nao-encontrado", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapGet("/saude", () => Results.Ok(new { status = "ok", servico = "tela" }));
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();
