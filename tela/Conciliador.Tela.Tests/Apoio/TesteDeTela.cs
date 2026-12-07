using System.Net;
using Conciliador.Tela.Acesso;
using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components.Compartilhado;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Conciliador.Tela.Tests.Apoio;

/// <summary>Guarda a sessão na memória, no lugar do sessionStorage do navegador.</summary>
public sealed class ArmazenamentoNaMemoria : IArmazenamentoDaSessao
{
    public Sessao? Guardada { get; set; }

    public Task<Sessao?> LerAsync() => Task.FromResult(Guardada);

    public Task GuardarAsync(Sessao sessao)
    {
        Guardada = sessao;
        return Task.CompletedTask;
    }

    public Task ApagarAsync()
    {
        Guardada = null;
        return Task.CompletedTask;
    }
}

/// <summary>
/// Base dos testes da tela (bUnit): monta os serviços que as páginas usam,
/// com a API falsa e a sessão na memória.
/// </summary>
public abstract class TesteDeTela : BunitContext
{
    protected ApiFalsa Api { get; } = new();
    protected ArmazenamentoNaMemoria Armazenamento { get; } = new();
    protected SessaoDoUsuario Sessao { get; }

    protected TesteDeTela()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Sessao = new SessaoDoUsuario(Armazenamento, TimeProvider.System);
        Services.AddSingleton<IClienteDaApi>(Api);
        Services.AddSingleton(new OpcoesDoPainel(TimeSpan.FromMilliseconds(20)));
        Services.AddSingleton(Sessao);
    }

    protected NavigationManager Navegacao => Services.GetRequiredService<NavigationManager>();

    /// <summary>Entra com o perfil pedido, como se o login já tivesse acontecido.</summary>
    protected Task Logar(string perfil) =>
        Sessao.EntrarAsync(new Sessao("token-falso", DateTimeOffset.UtcNow.AddHours(1), perfil, $"Pessoa {perfil}"));

    protected static ErroDaApi Erro(HttpStatusCode status, string titulo) =>
        new(status, titulo, new Dictionary<string, string[]>());
}
