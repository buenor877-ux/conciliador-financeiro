# ADR 0002. Polars no lugar do pandas

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O motor manipula tabelas de extratos e lançamentos.

## Decisão
Usar **Polars**.

## Alternativas consideradas
- pandas: o autor já conhece e tem mais material de estudo, mas é mais lento em volumes grandes.

## Consequências
- Mais velocidade e uma biblioteca moderna no portfólio.
- Sintaxe diferente do pandas: há uma curva de aprendizado.
- O openpyxl continua sendo usado para formatar o Excel.
