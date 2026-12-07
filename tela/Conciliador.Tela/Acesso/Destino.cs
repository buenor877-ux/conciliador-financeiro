namespace Conciliador.Tela.Acesso;

/// <summary>Para onde ir depois do login.</summary>
public static class Destino
{
    /// <summary>
    /// Evita "redirecionamento aberto": só aceita caminhos deste site, como /empresas/....
    /// Endereços de outro site (https://..., //site, \site) viram a página inicial.
    /// </summary>
    public static string Seguro(string? volta) =>
        volta is { Length: > 1 }
        && volta[0] == '/'
        && volta[1] != '/'
        && !volta.Contains('\\')
        && !volta.Contains(':')
            ? volta
            : "/";
}
