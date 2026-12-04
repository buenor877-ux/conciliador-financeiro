# Conciliador Financeiro

[![CI](https://github.com/buenor877-ux/conciliador-financeiro/actions/workflows/ci.yml/badge.svg)](https://github.com/buenor877-ux/conciliador-financeiro/actions/workflows/ci.yml)

Sistema que confere o **extrato do banco** contra os **lançamentos do financeiro** (contas a pagar e a receber), concilia o que bate e aponta o que não bate: pagamento em duplicidade, tarifa não lançada, cliente que pagou e não foi baixado.

> 🚧 Em construção. Projeto de portfólio com **dados fictícios**.

## Tecnologias

| Camada | Tecnologias |
|---|---|
| Motor de conciliação | Python · Polars · ofxtools · rapidfuzz · scikit-learn · FastAPI |
| API | C# · ASP.NET Core · EF Core · Dapper · FluentValidation · Serilog |
| Tela | Blazor |
| Dados e mensageria | PostgreSQL · RabbitMQ · Hangfire |
| Relatórios | openpyxl · QuestPDF · Metabase |
| Privacidade e IA | PrivaIA 2.0 · Gemini |
| Qualidade | pytest · xUnit · Testcontainers · SonarCloud · GitHub Actions · Docker Compose |

## Como rodar (desenvolvimento)

Pré-requisitos: Python 3.12+, .NET SDK 10 e Docker Desktop.

```powershell
# 1. Banco de dados
copy .env.example .env
docker compose up -d

# 2. Motor (Python)
cd motor
python -m venv .venv
.venv\Scripts\python -m pip install -e ".[dev]"
.venv\Scripts\python -m pytest

# 3. API (C#): testes dentro de um container
cd ..
.\scripts\testar_api.ps1
```

## Documentação

1. [Visão](docs/01_visao.md): o problema e o objetivo
2. [Requisitos](docs/02_requisitos.md): o que o sistema faz e o que fica de fora
3. [Arquitetura](docs/03_arquitetura.md): como as peças conversam
4. [Marcos](docs/04_marcos.md): o plano de entrega
5. [Decisões (ADRs)](docs/decisoes/README.md): por que cada tecnologia foi escolhida
6. [Relatórios](docs/relatorios/): o que foi feito em cada etapa
