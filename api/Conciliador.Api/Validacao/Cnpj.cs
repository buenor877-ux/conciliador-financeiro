namespace Conciliador.Api.Validacao;

/// <summary>Regras do CNPJ: 14 dígitos e os 2 dígitos verificadores corretos.</summary>
public static class Cnpj
{
    private static readonly int[] PesosPrimeiro = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    private static readonly int[] PesosSegundo = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    /// <summary>"11.222.333/0001-81" vira "11222333000181".</summary>
    public static string SoDigitos(string? texto) =>
        new((texto ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

    public static bool EhValido(string? texto)
    {
        var digitos = SoDigitos(texto);
        if (digitos.Length != 14 || digitos.Distinct().Count() == 1)
        {
            return false;
        }

        var numeros = digitos.Select(c => c - '0').ToArray();
        return numeros[12] == Verificador(numeros, PesosPrimeiro)
            && numeros[13] == Verificador(numeros, PesosSegundo);
    }

    private static int Verificador(int[] numeros, int[] pesos)
    {
        var soma = pesos.Select((peso, i) => peso * numeros[i]).Sum();
        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
