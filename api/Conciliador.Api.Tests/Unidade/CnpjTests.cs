using Conciliador.Api.Validacao;

namespace Conciliador.Api.Tests.Unidade;

public class CnpjTests
{
    [Theory]
    [InlineData("11.222.333/0001-81")]
    [InlineData("11222333000181")]
    [InlineData("11.444.777/0001-61")]
    public void Aceita_cnpj_valido_com_ou_sem_pontuacao(string cnpj) => Assert.True(Cnpj.EhValido(cnpj));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("11222333000182")] // segundo dígito verificador errado
    [InlineData("11222333000171")] // primeiro dígito verificador errado
    [InlineData("1122233300018")] // 13 dígitos
    [InlineData("00000000000000")] // todos iguais passam na conta, mas não existem
    public void Recusa_cnpj_invalido(string? cnpj) => Assert.False(Cnpj.EhValido(cnpj));

    [Fact]
    public void So_digitos_remove_pontuacao() =>
        Assert.Equal("11222333000181", Cnpj.SoDigitos("11.222.333/0001-81"));
}
