# ADR 0013. Somente dados fictícios

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
Extratos bancários são dados pessoais e sensíveis (LGPD).

## Decisão
O projeto usa **somente dados fictícios**, gerados por script em `dados_exemplo/`.

## Consequências
- Nenhum risco de expor dados reais no GitHub ou na demo.
- O gerador precisa imitar os formatos reais de bancos diferentes e incluir erros de propósito.
