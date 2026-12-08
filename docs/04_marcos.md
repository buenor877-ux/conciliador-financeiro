# 04. Marcos (backlog)

Cada marco é entregue em uma branch com pull request, passa no CI e no SonarCloud e termina com um relatório em `docs/relatorios/`.

| # | Marco | Semanas de foco (estimativa) |
|---|---|---|
| 0 | Planejamento (este documento) | — |
| 1 | Fundação | 1 |
| 2 | Motor de conciliação | 2 |
| 3 | API e banco de dados | 2 a 3 |
| 4 | Segurança | 1 a 2 |
| 5 | Tela | 2 |
| 6 | Processamento em fila | 1 a 2 |
| 7 | Regras inteligentes | 1 a 2 |
| 8 | Relatórios | 1 a 2 |
| 9 | PrivaIA 2.0 | 1 a 2 |
| 10 | Assistente com IA | 1 |
| 11 | Publicação | 1 |

---

## Marco 1. Fundação
- [x] `.gitignore` para Python e .NET
- [x] `docker-compose.yml` com PostgreSQL
- [x] Projeto Python do motor com `pyproject.toml`, Ruff e pytest (um teste de exemplo)
- [x] Solução .NET com projeto da API e projeto de testes xUnit (um teste de exemplo)
- [x] GitHub Actions: um job para Python e outro para .NET
- [x] SonarCloud ligado ao repositório, com selo no README

**Pronto quando:** `docker compose up` sobe o PostgreSQL e o CI fica verde nas duas linguagens.

## Marco 2. Motor de conciliação
- [x] Gerador de dados fictícios (extratos de 3 bancos + lançamentos), com erros de propósito
- [x] Leitor de OFX (próprio, ver ADR 0015) e de CSV (Polars)
- [x] Leitor de lançamentos em Excel/CSV
- [x] Conciliação em 3 níveis (RF07) com rapidfuzz
- [x] Detecção de duplicidade, lançamento faltando e movimento não ocorrido
- [x] Rota `POST /conciliar` no FastAPI

**Pronto quando:** os dados de exemplo chegam a 80% de conciliação automática, com testes.

## Marco 3. API e banco de dados
- [x] Entidades: Empresa, ContaBancaria, Importacao, Movimento, Lancamento, Conciliacao (+ Alerta)
- [x] EF Core com migrations; Dapper para consultas de relatório
- [x] Controllers com validação (FluentValidation)
- [x] Logs com Serilog; documentação com Scalar
- [x] API chama o motor por HTTP
- [x] Testes xUnit com Testcontainers (PostgreSQL real no teste)
- [x] Extra: API e motor no Docker Compose (ADR 0019)

**Pronto quando:** pelo Scalar dá para criar uma empresa, importar arquivos e ver o resultado salvo no banco.

## Marco 4. Segurança
- [x] ASP.NET Identity: cadastro e login
- [x] JWT com prazo de validade
- [x] Perfis: Administrador, Analista, Leitor
- [x] Filtro multiempresa (RNF02)
- [x] Tabela de auditoria
- [x] Extra: bloqueio após 5 senhas erradas; auditoria protegida por gatilho no banco (ADRs 0020 e 0021)

**Pronto quando:** um usuário de uma empresa não consegue ver dados de outra (com teste provando).

## Marco 5. Tela
- [x] Login
- [x] Envio de extrato e de lançamentos
- [x] Painel da conciliação: exatos, prováveis e pendentes
- [x] Confirmar, rejeitar e conciliar à mão
- [x] Extra: troca de senha; testes de contrato entre a tela e a API (ADR 0022)

**Pronto quando:** dá para fazer uma conciliação completa só pela tela.

## Marco 6. Processamento em fila
- [x] RabbitMQ no Docker Compose
- [x] Importações grandes vão para a fila; o motor consome
- [x] Hangfire com uma tarefa agendada (relatório diário)
- [x] Extra: limpeza de importações presas, confirmação em lote e listas em páginas de 100 (ADRs 0023 e 0024)

**Pronto quando:** um extrato de 50 mil linhas não trava a tela.

## Marco 7. Regras inteligentes
- [x] Cadastro de regras (RF09)
- [x] Modelo scikit-learn que aprende a categoria com as correções (RF10)
- [x] Extra: categorias por empresa, filtro "sem categoria" e "sugeridas" (ADR 0025)

**Pronto quando:** depois de corrigir a categoria de um tipo de lançamento, o sistema passa a sugerir sozinho.

## Marco 8. Relatórios
- [x] Excel do fechamento (openpyxl)
- [x] PDF do fechamento (QuestPDF)
- [x] Metabase no Docker, com painéis embutidos na tela

**Pronto quando:** o fechamento do mês sai em Excel e em PDF, e os painéis aparecem na tela.

## Marco 9. PrivaIA 2.0
- [x] Detectores novos: agência e conta, chave PIX aleatória
- [x] Nomes de pessoas: regra dos prefixos do extrato + spaCy
- [x] PrivaIA empacotado como biblioteca instalável

**Pronto quando:** os extratos de exemplo saem sem nenhum dado pessoal visível, com testes.

## Marco 10. Assistente com IA
- [x] Rota que explica uma divergência em português (Gemini)
- [x] Todo texto passa pelo PrivaIA antes da IA e é restaurado na resposta

**Pronto quando:** o assistente explica as divergências e os testes provam que nenhum dado pessoal saiu.

## Marco 11. Publicação
- [x] Demo online: https://conciliador-financeiro-bbn6epxbqumqfex9huhfaa.streamlit.app/
- [x] README final com prints e GIF
- [ ] Vídeo curto e post no LinkedIn (roteiro e rascunho em `docs/publicacao/`)
