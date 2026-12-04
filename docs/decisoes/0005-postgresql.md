# ADR 0005. PostgreSQL como banco de dados

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
Sistema com vários usuários e várias empresas ao mesmo tempo.

## Decisão
Usar **PostgreSQL**.

## Alternativas consideradas
- SQL Server: parceiro tradicional do C#, mas a hospedagem é mais cara.
- SQLite: não serve para muitos usuários simultâneos.
- MongoDB: dado financeiro pede tabelas e relacionamentos.

## Consequências
- Gratuito e aceito em qualquer nuvem.
- Roda no Docker no ambiente local e nos testes (Testcontainers).
