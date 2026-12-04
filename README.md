# Conciliador Financeiro

[![CI](https://github.com/buenor877-ux/conciliador-financeiro/actions/workflows/ci.yml/badge.svg)](https://github.com/buenor877-ux/conciliador-financeiro/actions/workflows/ci.yml)
[![Quality Gate](https://sonarcloud.io/api/project_badges/measure?project=buenor877-ux_conciliador-financeiro&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=buenor877-ux_conciliador-financeiro)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=buenor877-ux_conciliador-financeiro&metric=coverage)](https://sonarcloud.io/summary/new_code?id=buenor877-ux_conciliador-financeiro)

Sistema que confere o **extrato do banco** contra os **lançamentos do financeiro** (contas a pagar e a receber), concilia o que bate e aponta o que não bate: pagamento em duplicidade, tarifa não lançada, cliente que pagou e não foi baixado.

> 🚧 Em construção. Projeto de portfólio com **dados fictícios**.

## Tecnologias

| Camada | Tecnologias |
|---|---|
| Motor de conciliação | Python · Polars · rapidfuzz · scikit-learn · FastAPI |
| API | C# · ASP.NET Core · EF Core · Dapper · FluentValidation · Serilog |
| Tela | Blazor |
| Dados e mensageria | PostgreSQL · RabbitMQ · Hangfire |
| Relatórios | openpyxl · QuestPDF · Metabase |
| Privacidade e IA | PrivaIA 2.0 · Gemini |
| Qualidade | pytest · xUnit · Testcontainers · SonarCloud · GitHub Actions · Docker Compose |

## Como rodar (desenvolvimento)

Pré-requisitos: Python 3.12+, uv, .NET SDK 10 e Docker Desktop.

```powershell
# 1. Banco de dados
copy .env.example .env
docker compose up -d

# 2. Motor (Python)
python -m pip install uv
cd motor
uv sync
uv run python -m pytest

# Gerar os dados fictícios de exemplo (pasta dados_exemplo/)
uv run python -m motor.ficticio --saida ../dados_exemplo

# 3. API (C#): testes dentro de um container
cd ..
.\scripts\testar_api.ps1
```

## Documentação

1. [Visão](docs/01_visao.md): o problema e o objetivo
2. [Requisitos](docs/02_requisitos.md): o que o sistema faz e o que fica de fora
3. [Arquitetura](docs/03_arquitetura.md): como as peças conversam
4. [Marcos](docs/04_marcos.md): o plano de entrega
5. [Formatos](docs/05_formatos.md): arquivos aceitos e a resposta da API do motor
6. [Decisões (ADRs)](docs/decisoes/README.md): por que cada tecnologia foi escolhida
7. [Relatórios](docs/relatorios/): o que foi feito em cada etapa
