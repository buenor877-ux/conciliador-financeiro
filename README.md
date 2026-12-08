# Conciliador Financeiro

[![CI](https://github.com/buenor877-ux/conciliador-financeiro/actions/workflows/ci.yml/badge.svg)](https://github.com/buenor877-ux/conciliador-financeiro/actions/workflows/ci.yml)
[![Quality Gate](https://sonarcloud.io/api/project_badges/measure?project=buenor877-ux_conciliador-financeiro&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=buenor877-ux_conciliador-financeiro)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=buenor877-ux_conciliador-financeiro&metric=coverage)](https://sonarcloud.io/summary/new_code?id=buenor877-ux_conciliador-financeiro)

Sistema que confere o **extrato do banco** contra os **lançamentos do financeiro** (contas a pagar e a receber), concilia o que bate e aponta o que não bate: pagamento em duplicidade, tarifa não lançada, cliente que pagou e não foi baixado.

> Projeto de portfólio com **dados fictícios**.

**[Abra a demonstração no navegador](https://conciliador-financeiro-bbn6epxbqumqfex9huhfaa.streamlit.app/)** (só o motor de conciliação, sem login).

![Passeio pelas telas: empresa, conciliação, pendências, alertas e fechamento do mês](docs/imagens/passeio.gif)

## O que ele faz

- Lê o extrato (OFX ou CSV) e a planilha do financeiro e **concilia em 3 níveis**: igual (sozinho), parecido (a pessoa confirma) e sem par.
- **Aponta divergências:** duplicidade, movimento sem lançamento, lançamento que não ocorreu e valor diferente.
- Categoriza por **regras** e aprende com as correções.
- Arquivos grandes vão para uma **fila**; a tela não trava.
- **Fechamento do mês** em Excel e PDF, com painéis.
- **Assistente com IA** que explica uma divergência e só recebe o texto sem nomes e sem CPF.
- Login, 3 perfis, separação entre empresas e auditoria.

| Conciliação | Alertas |
|---|---|
| ![Painel da conciliação](docs/imagens/3-conciliacao.png) | ![Alertas com o botão Explicar com IA](docs/imagens/5-alertas.png) |
| **Pendências** | **Fechamento do mês** |
| ![Linhas sem par dos dois lados](docs/imagens/4-pendentes.png) | ![Totais do mês e botões de Excel e PDF](docs/imagens/6-fechamento.png) |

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

## Como rodar

Pré-requisito: Docker Desktop.

```powershell
copy .env.example .env
docker compose up -d --build
```

| Endereço | O que é |
|---|---|
| http://localhost:5200 | Tela (Blazor): login, envio dos arquivos e painel da conciliação |
| http://localhost:5100/scalar | API (C#) com documentação interativa |
| http://localhost:8000/docs | Motor (Python) |
| http://localhost:15672 | Painel do RabbitMQ (usuário e senha do `.env`) |
| http://localhost:3000 | Metabase (`METABASE_ADMIN_EMAIL` e `METABASE_ADMIN_SENHA` do `.env`) |

**Primeiro acesso:** no `.env`, troque `JWT_CHAVE` por um valor aleatório e defina `ADMIN_EMAIL`, `ADMIN_SENHA` e `RABBITMQ_PASSWORD` (só letras e números). Na primeira partida a API cria esse Administrador. Entre na tela com esse e-mail e senha. No Scalar, use `POST /auth/login` e cole o `token` na parte de autenticação (**Bearer**).

**Painéis:** preencha também as 5 linhas `METABASE_...` do `.env` (o `.env.example` mostra como). Na primeira subida o Metabase leva vários minutos para ficar pronto. Ele pede cerca de 1 GB de memória do Docker.

**Assistente com IA (opcional):** coloque uma chave do Gemini em `GEMINI_API_KEY` no `.env`. Os dados pessoais são mascarados pelo PrivaIA antes de sair.

Arquivos de exemplo para importar estão em `dados_exemplo/`.

## Demonstração só do motor

Uma página Streamlit que roda o motor nos dados de exemplo, sem banco e sem login. Está [publicada aqui](https://conciliador-financeiro-bbn6epxbqumqfex9huhfaa.streamlit.app/). Para rodar no seu computador:

```powershell
python -m pip install -r demo/requirements.txt
python -m streamlit run demo/app.py
```

## Como desenvolver

Pré-requisitos: Python 3.12+, uv, .NET SDK 10 e Docker Desktop.

```powershell
# Motor (Python)
python -m pip install uv
cd motor
uv sync
uv run python -m pytest

# Gerar os dados fictícios de exemplo (pasta dados_exemplo/)
uv run python -m motor.ficticio --saida ../dados_exemplo

# Um extrato grande, para ver a fila funcionar (pasta dados_exemplo/grande/)
uv run python -m motor.ficticio --saida ../dados_exemplo --grande 50000

# API e tela (C#): testes dentro de um container, com PostgreSQL de verdade (Testcontainers)
cd ..
.\scripts\testar_api.ps1

# Motor dentro de um container (use se o Windows bloquear alguma DLL do Python)
.\scripts\testar_motor.ps1
```

## Documentação

1. [Visão](docs/01_visao.md): o problema e o objetivo
2. [Requisitos](docs/02_requisitos.md): o que o sistema faz e o que fica de fora
3. [Arquitetura](docs/03_arquitetura.md): como as peças conversam
4. [Marcos](docs/04_marcos.md): o plano de entrega
5. [Formatos](docs/05_formatos.md): arquivos aceitos e as rotas das APIs
6. [Decisões (ADRs)](docs/decisoes/README.md): por que cada tecnologia foi escolhida
7. [Relatórios](docs/relatorios/): o que foi feito em cada etapa
