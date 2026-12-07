using Conciliador.Tela.Acesso;
using Conciliador.Tela.Cliente;
using Microsoft.AspNetCore.Components;

namespace Conciliador.Tela.Components.Compartilhado;

/// <summary>
/// Base das páginas que chamam a API. Trata os erros num lugar só:
/// sessão vencida (401) volta ao login; os outros erros viram uma mensagem na tela.
/// </summary>
public abstract class PaginaComApi : ComponentBase
{
    [Inject] protected IClienteDaApi Api { get; set; } = default!;
    [Inject] protected SessaoDoUsuario Sessao { get; set; } = default!;
    [Inject] protected NavigationManager Navegacao { get; set; } = default!;

    /// <summary>Mensagem de erro da última ação, mostrada no topo da página.</summary>
    protected string? Erro { get; set; }

    /// <summary>Mensagem de sucesso da última ação.</summary>
    protected string? Aviso { get; set; }

    /// <summary>Verdadeiro enquanto uma chamada está em andamento (desliga os botões).</summary>
    protected bool Ocupado { get; private set; }

    /// <summary>Executa a ação; devolve verdadeiro se deu certo.</summary>
    /// <param name="acao">Chamada à API.</param>
    /// <param name="sessaoVencidaVoltaAoLogin">
    /// Verdadeiro: 401 quer dizer "sessão vencida" e volta ao login.
    /// Falso só na própria página de login, onde 401 quer dizer "senha errada".
    /// </param>
    protected async Task<bool> Tentar(Func<Task> acao, bool sessaoVencidaVoltaAoLogin = true)
    {
        Erro = null;
        Aviso = null;
        Ocupado = true;
        try
        {
            await acao();
            return true;
        }
        catch (ErroDaApi erro) when (erro.SessaoAcabou && sessaoVencidaVoltaAoLogin)
        {
            await Sessao.SairAsync();
            Navegacao.NavigateTo("/login");
            return false;
        }
        catch (ErroDaApi erro)
        {
            Erro = erro.ParaMostrar();
            return false;
        }
        catch (HttpRequestException)
        {
            Erro = "Não foi possível falar com a API. Confira se ela está no ar.";
            return false;
        }
        finally
        {
            Ocupado = false;
        }
    }
}
