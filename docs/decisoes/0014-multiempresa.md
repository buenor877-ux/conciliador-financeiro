# ADR 0014. Multiempresa desde o início

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
Escritórios de contabilidade atendem vários clientes. Adicionar multiempresa depois exige refazer o banco.

## Decisão
Toda tabela de negócio tem `empresa_id` desde o Marco 3. O filtro por empresa entra no Marco 4.

## Consequências
- O sistema já nasce pronto para virar produto.
- Todo teste de acesso a dados precisa provar que uma empresa não vê os dados de outra.
