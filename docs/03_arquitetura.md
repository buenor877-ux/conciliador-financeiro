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
| Motor | Python (FastAPI) | ler arquivos, conciliar, aprender categorias, montar o Excel | `motor/` |
| PostgreSQL | — | guardar tudo | serviço no Docker |
| RabbitMQ | — | fila de importações grandes | serviço no Docker |
| Metabase | — | painéis; lê só as visões do esquema `paineis` (ADR 0026) | serviço no Docker |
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
    T->>A: POST /empresas/{id}/contas/{id}/importacoes
    A->>DB: este extrato (hash SHA-256) já entrou nesta conta?
    alt já entrou
        A-->>T: 409 Conflict (RF06)
    else é novo
        A->>M: POST /conciliar (extrato + lançamentos)
        M-->>A: linhas lidas, pares, alertas e resumo
        A->>DB: grava tudo numa única transação
        A-->>T: 201 + resumo da conciliação
    end
    T-->>U: painel com o que precisa de atenção
```

Se o motor recusar o arquivo, a API responde **422**; se o motor estiver fora do ar, **503**. Nos dois casos nada é gravado.

## Fluxo de uma importação grande (fila)

Quando os 2 arquivos somam 256 KB ou mais, eles vão pela **fila** (ADR 0023):

```mermaid
sequenceDiagram
    participant T as Tela
    participant A as API C#
    participant R as RabbitMQ
    participant M as motor-fila
    participant DB as PostgreSQL
    T->>A: POST importacoes
    A->>DB: grava a importação como NaFila
    A->>R: pedido (os 2 arquivos)
    A-->>T: 202 recebido
    R->>M: entrega o pedido
    M->>R: resultado
    R->>A: entrega o resultado
    A->>DB: grava tudo e marca Concluida
    loop a cada 3 segundos
        T->>A: já terminou?
    end
```

## Categorias

Depois de gravar uma importação, a API dá categoria às linhas do extrato (ADR 0025): aplica as **regras** da empresa e, para o resto, chama `POST /categorizar` no motor, enviando as **correções** já feitas. Quando a pessoa corrige uma linha, a API repete isso para a importação inteira.

## Tarefas agendadas e fila

O `motor-fila` é a mesma imagem do motor, rodando outro processo. A API também roda as **tarefas agendadas** com Hangfire (ADR 0024).

## Portas (ambiente local)

| Serviço | Porta |
|---|---|
| Tela | 5200 |
| API | 5100 |
| Motor | 8000 |
| PostgreSQL | 5432 |
| RabbitMQ (painel) | 15672 |
| Metabase | 3000 |
