from decimal import Decimal

import pytest

from motor.dinheiro import formatar, para_centavos


@pytest.mark.parametrize(
    ("entrada", "esperado"),
    [
        ("1.500,00", 150000),
        ("-49,90", -4990),
        ("1500.00", 150000),
        ("-49.9", -4990),
        ("R$ 2.000,5", 200050),
        (Decimal("10.005"), 1001),  # arredonda meio para cima
        (12, 1200),
        (0.1 + 0.2, 30),  # o erro do float não passa para o centavo
    ],
)
def test_para_centavos(entrada, esperado):
    assert para_centavos(entrada) == esperado


def test_para_centavos_recusa_texto_invalido():
    with pytest.raises(ValueError, match="inválido"):
        para_centavos("abc")


def test_formatar():
    assert formatar(150000) == "1500.00"
    assert formatar(-4990) == "-49.90"
    assert formatar(5) == "0.05"
