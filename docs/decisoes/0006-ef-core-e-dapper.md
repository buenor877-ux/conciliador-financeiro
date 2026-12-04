# ADR 0006. EF Core no dia a dia, Dapper nos relatórios

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
A API grava e lê dados do PostgreSQL.

## Decisão
- **EF Core** para cadastros e gravações, com migrations.
- **Dapper** para consultas pesadas de relatório, com SQL escrito à mão.

## Consequências
- Produtividade no dia a dia e controle total onde a velocidade importa.
- Duas formas de acessar o banco: cada uma tem lugar definido para não virar bagunça.
