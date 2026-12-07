using System.Globalization;
using System.Text;

namespace Conciliador.Api.Servicos;

/// <summary>Compara textos sem ligar para maiúsculas, acentos e espaços repetidos.</summary>
public static class TextoDeRegra
{
    public static string Normalizar(string texto)
    {
        var semAcento = texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Join(' ', string.Concat(semAcento)
            .ToUpperInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
