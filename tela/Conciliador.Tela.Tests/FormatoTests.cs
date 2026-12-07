namespace Conciliador.Tela.Tests;

public class FormatoTests
{
    [Theory]
    [InlineData("1234.56", "R$ 1.234,56")]
    [InlineData("-1993.14", "-R$ 1.993,14")]
    [InlineData("0", "R$ 0,00")]
    [InlineData("1000000", "R$ 1.000.000,00")]
    public void Dinheiro_no_formato_brasileiro(string valor, string esperado) =>
        Assert.Equal(esperado, Formato.Dinheiro(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Data_porcentagem_e_cnpj()
    {
        Assert.Equal("05/11/2026", Formato.Data(new DateOnly(2026, 11, 5)));
        Assert.Equal("92,7%", Formato.Porcentagem(0.9271m));
        Assert.Equal("11.444.777/0001-61", Formato.Cnpj("11444777000161"));
        Assert.Equal("123", Formato.Cnpj("123"));
    }

    [Fact]
    public void Data_e_hora_no_horario_de_brasilia()
    {
        var utc = new DateTimeOffset(2026, 12, 6, 15, 30, 0, TimeSpan.Zero);

        Assert.Equal("06/12/2026 12:30", Formato.DataHora(utc));
    }
}
