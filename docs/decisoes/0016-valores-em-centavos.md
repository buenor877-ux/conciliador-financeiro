# ADR 0016. Valores em centavos (inteiro) dentro do motor

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O RNF01 proíbe `float` para dinheiro. O Polars tem tipo `Decimal`, mas comparar e juntar tabelas por `Decimal` é mais lento e tem menos recursos que por inteiro.

## Decisão
Dentro do motor, todo valor é um **inteiro em centavos** (`R$ 15,00 = 1500`).
- Entrada: `dinheiro.para_centavos()` converte texto, `Decimal` ou o `float` do Excel (pelo texto, nunca pela conta).
- Saída: `dinheiro.formatar()` devolve texto com ponto decimal (`"1500.00"`).

## Consequências
- Comparação exata e rápida; nenhum erro de centavo.
- A API responde valores como **texto**, não como número JSON, para o C# converter direto para `decimal` sem passar por `double`.
