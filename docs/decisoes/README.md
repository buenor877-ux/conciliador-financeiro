# Decisões de arquitetura (ADRs)

Um **ADR** (Architecture Decision Record) registra **uma decisão**: o contexto, o que foi decidido, as alternativas e as consequências. Serve para qualquer pessoa entender, meses depois, **por que** o projeto é como é.

| ADR | Decisão |
|---|---|
| [0001](0001-python-e-csharp.md) | Python para dados, C# para o sistema (o ofxtools foi trocado: ver 0015) |
| [0002](0002-polars.md) | Polars no lugar do pandas |
| [0003](0003-fastapi-no-motor.md) | FastAPI para expor o motor |
| [0004](0004-http-e-rabbitmq.md) | HTTP primeiro, RabbitMQ depois |
| [0005](0005-postgresql.md) | PostgreSQL como banco de dados |
| [0006](0006-ef-core-e-dapper.md) | EF Core no dia a dia, Dapper nos relatórios |
| [0007](0007-controllers.md) | API com Controllers |
| [0008](0008-blazor.md) | Tela em Blazor (detalhado em 0022) |
| [0009](0009-identity-e-jwt.md) | Login com ASP.NET Identity e JWT |
| [0010](0010-metabase.md) | Metabase para os painéis |
| [0011](0011-sonarcloud.md) | SonarCloud para qualidade e segurança |
| [0012](0012-privaia-como-biblioteca.md) | PrivaIA 2.0 como biblioteca |
| [0013](0013-dados-ficticios.md) | Somente dados fictícios |
| [0014](0014-multiempresa.md) | Multiempresa desde o início |
| [0015](0015-leitor-ofx-proprio.md) | Leitor de OFX próprio no lugar do ofxtools |
| [0016](0016-valores-em-centavos.md) | Valores em centavos (inteiro) dentro do motor |
| [0017](0017-uv.md) | uv para gerenciar o Python |
| [0018](0018-modelo-do-banco.md) | Modelo do banco: Guid v7, snake_case e regras garantidas por índice |
| [0019](0019-api-e-motor-no-docker.md) | API e motor rodando no Docker já no Marco 3 |
| [0020](0020-perfis-e-acesso-por-empresa.md) | Perfis, acesso por empresa (404 para quem é de fora) e JWT HS256 |
| [0021](0021-auditoria-somente-inclusao.md) | Auditoria explícita, na mesma transação e somente inclusão |
| [0022](0022-tela-blazor-server.md) | Tela em Blazor Server, token só no servidor e testes de contrato |
| [0023](0023-fila-rabbitmq.md) | Importações grandes pela fila (RabbitMQ) |
| [0024](0024-tarefas-agendadas-hangfire.md) | Tarefas agendadas com Hangfire |
| [0025](0025-categorias-regras-e-vizinho.md) | Categorias: regras primeiro, depois aprender com as correções |
| [0026](0026-paineis-metabase-embutido.md) | Painéis do Metabase dentro da tela, com link assinado por empresa |
| [0027](0027-fechamento-excel-e-pdf.md) | Fechamento do mês: Excel no motor, PDF na API |
| [0028](0028-privaia-dentro-do-motor.md) | Como o PrivaIA entra no motor |
| [0029](0029-assistente-com-gemini.md) | Assistente com IA: Gemini, chamado só pelo motor |
| [0030](0030-demonstracao-no-streamlit.md) | Demonstração on-line só do motor, no Streamlit |

## Como escrever um novo ADR
Copie um existente, use o próximo número e preencha: **Contexto**, **Decisão**, **Alternativas consideradas**, **Consequências**. Uma decisão nunca é apagada: se mudar, cria-se um ADR novo que **substitui** o antigo.
