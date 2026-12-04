# 03. Arquitetura

## Visão geral

```mermaid
flowchart LR
    U[Usuário] --> T[Tela<br/>Blazor]
    T --> A[API<br/>C# ASP.NET Core]
    A --> DB[(PostgreSQL)]
    A -- HTTP --> M[Motor<br/>Python FastAPI]
    A -- fila --> R[[RabbitMQ]]
    R --> M
    M --> P[PrivaIA 2.0]
    P --> G[Gemini]
    MB[Metabase] --> DB
    T -. painéis .-> MB
```

## As peças

| Peça | Linguagem | Responsabilidade | Pasta |
|---|---|---|---|
| Tela | C# (Blazor) | o que o usuário vê e clica | `tela/` |
| API | C# (ASP.NET Core) | regras de negócio, login, empresas, histórico, auditoria | `api/` |
| Motor | Python (FastAPI) | ler arquivos, conciliar, aprender categorias, gerar Excel | `motor/` |
| PostgreSQL | — | guardar tudo | serviço no Docker |
| RabbitMQ | — | fila de importações grandes | serviço no Docker |
| Metabase | — | painéis | serviço no Docker |
| PrivaIA 2.0 | Python | mascarar dados pessoais antes da IA | biblioteca usada pelo motor |

**Regra de ouro:** só a **API** grava no banco de dados. O motor calcula e devolve o resultado; quem salva é a API. Assim existe um único dono dos dados.

## Fluxo de uma importação

```mermaid
sequenceDiagram
    actor U as Usuário
    participant T as Tela
    participant A as API C#
    participant M as Motor Python
    participant DB as PostgreSQL
    U->>T: envia extrato.ofx
    T->>A: POST /importacoes
    A->>DB: registra a importação
    A->>M: POST /conciliar (extrato + lançamentos)
    M-->>A: pares exatos, prováveis e pendentes
    A->>DB: salva o resultado
    A-->>T: resumo da conciliação
    T-->>U: painel com o que precisa de atenção
```

A partir do Marco 6, arquivos grandes vão pela **fila** (RabbitMQ): a API responde na hora "recebido" e o motor processa em segundo plano.

## Portas (ambiente local)

| Serviço | Porta |
|---|---|
| Tela | 5000 |
| API | 5100 |
| Motor | 8000 |
| PostgreSQL | 5432 |
| RabbitMQ (painel) | 15672 |
| Metabase | 3000 |
