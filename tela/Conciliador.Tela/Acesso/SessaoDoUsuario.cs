using System.Security.Cryptography;
using Conciliador.Tela.Cliente;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Conciliador.Tela.Acesso;

/// <summary>Onde a sessão fica guardada entre um recarregar de página e outro.</summary>
public interface IArmazenamentoDaSessao
{
    Task<Sessao?> LerAsync();
    Task GuardarAsync(Sessao sessao);
    Task ApagarAsync();
}

/// <summary>
/// Guarda a sessão no sessionStorage do navegador, CRIPTOGRAFADA pelo servidor (Data Protection).
/// O JavaScript da página não consegue ler o token, e a sessão some quando a aba fecha.
/// </summary>
public sealed class ArmazenamentoProtegido(ProtectedSessionStorage armazenamento) : IArmazenamentoDaSessao
{
    private const string Chave = "sessao";

    public async Task<Sessao?> LerAsync()
    {
        try
        {
            var lido = await armazenamento.GetAsync<Sessao>(Chave);
            return lido.Success ? lido.Value : null;
        }
        catch (CryptographicException)
        {
            // A tela reiniciou e trocou as chaves: a sessão antiga não abre mais. Entra de novo.
            await ApagarAsync();
            return null;
        }
    }

    public async Task GuardarAsync(Sessao sessao) => await armazenamento.SetAsync(Chave, sessao);

    public async Task ApagarAsync() => await armazenamento.DeleteAsync(Chave);
}

/// <summary>
/// Quem está logado nesta aba do navegador: token, nome e perfil.
/// Vive enquanto a conexão da tela (circuito do Blazor) existir; o token nunca vai para o JavaScript.
/// </summary>
public sealed class SessaoDoUsuario(IArmazenamentoDaSessao armazenamento, TimeProvider relogio) : IFornecedorDeToken
{
    private Sessao? _atual;
    private bool _carregada;

    /// <summary>Avisa o cabeçalho da tela quando alguém entra ou sai.</summary>
    public event Action? Mudou;

    public string? Token => EstaLogado ? _atual!.Token : null;
    public string Nome => _atual?.Nome ?? string.Empty;
    public string Perfil => _atual?.Perfil ?? string.Empty;
    public bool EstaLogado => _atual is not null && _atual.ExpiraEm > relogio.GetUtcNow();
    public bool PodeEditar => EstaLogado && Perfis.PodeEditar(Perfil);
    public bool EhAdministrador => EstaLogado && Perfil == Perfis.Administrador;

    /// <summary>Lê a sessão guardada uma vez por conexão (ex.: depois de apertar F5).</summary>
    public async Task CarregarAsync()
    {
        if (_carregada)
        {
            return;
        }

        _atual = await armazenamento.LerAsync();
        _carregada = true;
    }

    public async Task EntrarAsync(Sessao sessao)
    {
        _atual = sessao;
        _carregada = true;
        await armazenamento.GuardarAsync(sessao);
        Mudou?.Invoke();
    }

    public async Task SairAsync()
    {
        _atual = null;
        _carregada = true;
        await armazenamento.ApagarAsync();
        Mudou?.Invoke();
    }
}
