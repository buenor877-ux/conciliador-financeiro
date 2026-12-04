"""Conversão de valores monetários.

Regra do projeto (RNF01): dinheiro nunca em float.
Dentro do motor, todo valor é um **inteiro em centavos** (R$ 15,00 = 1500).
Inteiros não têm erro de arredondamento e comparam exato.
"""

from decimal import ROUND_HALF_UP, Decimal, InvalidOperation

CENTAVO = Decimal("0.01")


def para_centavos(valor: str | int | float | Decimal) -> int:
    """Converte um valor em reais para centavos.

    Aceita o formato brasileiro ("1.500,00", "-49,90") e o formato
    com ponto decimal ("1500.00", "-49.9").
    Um float (vindo do Excel) é convertido pelo seu texto, nunca pela conta.
    """
    if isinstance(valor, Decimal):
        decimal = valor
    elif isinstance(valor, int | float):
        decimal = Decimal(str(valor))
    else:
        decimal = _texto_para_decimal(valor)
    # scaleb(2) desloca a vírgula 2 casas: 15.00 -> 1500 (sem multiplicação)
    return int(decimal.quantize(CENTAVO, rounding=ROUND_HALF_UP).scaleb(2))


def formatar(centavos: int) -> str:
    """Centavos para texto com ponto decimal: 150000 -> "1500.00"."""
    # scaleb(-2) desloca a vírgula 2 casas para a esquerda: 1500 -> 15.00
    return str(Decimal(centavos).scaleb(-2))


def _texto_para_decimal(texto: str) -> Decimal:
    limpo = texto.strip().replace("R$", "").replace(" ", "")
    if "," in limpo:
        # formato brasileiro: o ponto separa milhar, a vírgula separa centavos
        limpo = limpo.replace(".", "").replace(",", ".")
    try:
        return Decimal(limpo)
    except InvalidOperation as erro:
        raise ValueError(f"Valor monetário inválido: {texto!r}") from erro
