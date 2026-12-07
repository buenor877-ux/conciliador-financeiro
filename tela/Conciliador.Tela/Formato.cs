using System.Globalization;

namespace Conciliador.Tela;

/// <summary>Valores e datas no jeito brasileiro (R$ 1.234,56 e 05/11/2026), sem depender da cultura do servidor.</summary>
public static class Formato
{
    private static readonly NumberFormatInfo Brasil = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NegativeSign = "-",
    };

    public static string Dinheiro(decimal valor) =>
        (valor < 0 ? "-R$ " : "R$ ") + Math.Abs(valor).ToString("#,##0.00", Brasil);

    public static string Data(DateOnly data) => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string DataHora(DateTimeOffset quando) =>
        quando.ToOffset(TimeSpan.FromHours(-3)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>0,9271 vira "92,7%".</summary>
    public static string Porcentagem(decimal fracao) => (fracao * 100).ToString("0.0", Brasil) + "%";

    private static readonly string[] Meses =
    [
        "janeiro", "fevereiro", "março", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
    ];

    /// <summary>"2026-11" vira "novembro de 2026".</summary>
    public static string Mes(string anoMes) =>
        DateOnly.TryParseExact(anoMes, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)
            ? $"{Meses[data.Month - 1]} de {data.Year}"
            : anoMes;

    public static string Cnpj(string digitos) =>
        digitos.Length == 14
            ? $"{digitos[..2]}.{digitos[2..5]}.{digitos[5..8]}/{digitos[8..12]}-{digitos[12..]}"
            : digitos;
}
