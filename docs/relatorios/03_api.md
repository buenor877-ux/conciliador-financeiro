# Relatório 03. API e banco de dados

- **Data:** 04/12/2026
- **Branch:** `marco-3/api`
- **Marco:** 3

## 1. O que foi feito
- **7 tabelas no PostgreSQL**, criadas por migration do EF Core: `empresas`, `contas_bancarias`, `importacoes`, `movimentos`, `lancamentos`, `conciliacoes` e `alertas`.
- **11 rotas na API**, em 3 controllers: empresas, contas bancárias e importações.
- **Importação completa:** a API recebe os 2 arquivos, manda ao motor, grava o resultado e devolve o resumo.
- **Extrato repetido recusado (RF06):** a API compara a "impressão digital" (hash SHA-256) do arquivo.
- **Validação** com FluentValidation: CNPJ com dígito verificador, banco com 3 dígitos, extensão e tamanho dos arquivos.
- **Logs** com Serilog: cada linha mostra o identificador da requisição (RNF08).
- **Documentação interativa** com Scalar em `/scalar` (RNF09).
- **47 testes em C#**, com PostgreSQL de verdade (Testcontainers) e um motor falso.
- **Docker Compose** agora sobe PostgreSQL + motor + API (ADR 0019).
- **Motor (Python):** passou a devolver também as linhas lidas e a recusar ids repetidos. São 49 testes.
- Documentos: ADRs 0018 e 0019; `03_arquitetura.md` e `05_formatos.md` atualizados.

## 2. Resultado de ponta a ponta (API → motor → banco)
| Banco | Movimentos | Exatos | Prováveis | Alertas | Taxa automática | Mesmo arquivo de novo |
|---|---|---|---|---|---|---|
| Aurora (OFX) | 96 | 71 | 18 | 10 | 92,7% | 409 (recusado) |
| Horizonte (OFX) | 96 | 71 | 18 | 10 | 92,7% | 409 (recusado) |
| Litoral (CSV) | 96 | 63 | 26 | 10 | 92,7% | 409 (recusado) |

- Os números batem com o relatório 02: nada se perdeu no caminho até o banco.
- Uma importação leva de 0,3 a 1,2 segundo. A primeira é a mais lenta, porque a API ainda está "aquecendo".

## 3. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| ASP.NET Core Controllers | Classes que recebem as requisições HTTP | As 11 rotas da API | `Controllers/` |
| EF Core | Tradutor entre classes C# e tabelas (ORM) | Gravar empresas, contas e importações | `Dados/ConciliadorDbContext.cs` |
| Migration | Arquivo que cria/altera tabelas, gerado pelo EF | Criar as 7 tabelas; roda sozinho ao iniciar a API | `Dados/Migrations/` |
| `IEntityTypeConfiguration` | Configuração de uma tabela (tamanho, índice, chave) | Uma classe por tabela | `Dados/Mapeamentos.cs` |
| Npgsql | Driver do PostgreSQL para .NET | Conexão usada pelo EF Core e pelo Dapper | `Program.cs` |
| EFCore.NamingConventions | Converte nomes para `snake_case` | `ContaBancariaId` vira `conta_bancaria_id` | `Program.cs` |
| Dapper | Executa SQL escrito à mão e preenche objetos | Consultas com JOIN (conciliações e pendências) | `Dados/ConsultasDeImportacao.cs` |
| FluentValidation | Regras de validação escritas como frases | Recusar dado errado antes de gravar | `Validacao/` |
| Filtro de ação (`IAsyncActionFilter`) | Código que roda antes de todo controller | Chamar o validador certo automaticamente | `Validacao/FiltroDeValidacao.cs` |
| ProblemDetails | Formato padrão de erro (RFC 9457) | Todos os erros 400/404/409/422/503 | `Erros/TratadorDeErros.cs` |
| `IExceptionHandler` | Captura exceções em um lugar só | Transformar erro do motor em 422 ou 503 | `Erros/TratadorDeErros.cs` |
| `HttpClient` tipado | Cliente HTTP criado pela fábrica do ASP.NET | Falar com o motor Python | `Motor/ClienteMotor.cs` |
| `MultipartFormDataContent` | Envio de arquivos por HTTP | Mandar extrato e lançamentos ao motor | `Motor/ClienteMotor.cs` |
| `System.Text.Json` | Leitor/escritor de JSON do .NET | Ler a resposta `snake_case` do motor | `Motor/ClienteMotor.cs` |
| SHA-256 | Função que gera a "impressão digital" de um arquivo | Detectar extrato repetido (RF06) | `Servicos/ServicoDeImportacao.cs` |
| Serilog | Biblioteca de logs estruturados | Log de cada requisição e de cada importação | `Program.cs`, `appsettings.json` |
| OpenAPI + Scalar | Descrição da API + tela para testar | Documentação em `/scalar` | `Program.cs` |
| `TimeProvider` | Relógio que pode ser trocado no teste | Data de criação dos registros | `Servicos/Relogio.cs` |
| Testcontainers | Cria containers a partir do código do teste | PostgreSQL real em cada execução dos testes | `Apoio/FabricaDaApi.cs` |
| `WebApplicationFactory` | Sobe a API inteira em memória | Testes de integração por HTTP | `Apoio/FabricaDaApi.cs` |
| Dockerfile multi-stage | Imagem em 2 etapas: compila, depois só o runtime | Imagem da API menor e sem compilador | `api/Dockerfile` |

## 4. Decisões
- **Guid v7 como chave (ADR 0018).** O id começa pela data e hora, então sai quase em ordem. Não revela quantos registros existem.
- **Nomes `snake_case` (ADR 0018).** É o padrão do PostgreSQL. O SQL do Dapper e do Metabase fica sem aspas.
- **Regras de negócio também no banco (ADR 0018).** Índices únicos garantem o RF06 (extrato repetido) e o um-para-um do RF07. Mesmo se o código falhar, o banco recusa.
- **Tabela `alertas` a mais.** Não estava na lista do marco. O motor devolve alertas, e eles precisam ficar guardados para a tela (Marco 5).
- **O motor devolve as linhas lidas.** Antes ele devolvia só os pares. A API precisa de todas as linhas para gravar os movimentos pendentes.
- **O motor recusa ids repetidos.** O id do arquivo vira a ligação entre o resultado e o banco. Repetido = ligação errada.
- **A importação só é gravada depois do motor responder.** Se o motor falhar, nada fica pela metade no banco. O desenho em `03_arquitetura.md` foi atualizado.
- **Tudo numa transação só.** Um `SaveChanges` grava importação, movimentos, lançamentos, conciliações e alertas juntos, ou nada.
- **Provável fica como "Sugerida", exato fica como "Conciliada".** A confirmação do provável é do Marco 5.
- **EF Core grava, Dapper lê relatórios (ADR 0006).** As consultas com JOIN ficaram mais claras em SQL.
- **Hora cortada nos microssegundos.** O PostgreSQL guarda até o microssegundo e o .NET vai além. Sem o corte, a data devolvida ao criar era diferente da lida depois (um teste pegou isso).
- **API e motor no Docker já agora (ADR 0019).** O Windows bloqueia o `dotnet run`, então o Scalar só pode ser usado com a API no container.
- **Sem login ainda.** Qualquer um acessa qualquer empresa. O filtro por usuário é o Marco 4. As rotas já levam o `empresaId` para facilitar.

## 4.1 Correções depois do 1º push (PR #3)
| Onde apontou | O que era | Correção |
|---|---|---|
| CI, job Motor: `ruff format --check` | Uma linha em branco antes da 1ª linha do `motor/src/motor/app.py` | Linha removida; o arquivo voltou a ser igual ao da `main` |
| Sonar, CA1861 (5 vezes) | Avisos dentro da migration, que é código **gerado** pelo EF | Pasta `Migrations/` fora da análise do Sonar |
| Sonar, CA1873 | O log da importação montava a lista de valores mesmo com o log desligado | Log com `[LoggerMessage]`: o C# gera o código na compilação e não monta nada à toa |

**Ponto de estudo:** antes de cada commit, rode `python -m uv run ruff format --check .` na pasta `motor`. É o mesmo teste do CI.

## 5. Como conferir
### 5.1 Testes
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
.\scripts\testar_api.ps1
```
Deve mostrar `Passed! - Failed: 0, Passed: 47`.

```powershell
cd motor
python -m uv run python -m pytest
```
Deve mostrar `49 passed`.

### 5.2 Usar pelo Scalar
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
docker compose up -d --build
```
1. Abra http://localhost:5100/scalar.
2. **Empresas → POST /empresas.** Corpo: `{"nome": "Minha Empresa", "cnpj": "11.444.777/0001-61"}`. Copie o `id`.
3. **ContasBancarias → POST.** Cole o id da empresa. Corpo: `{"banco": "341", "agencia": "1234", "numero": "5678-9"}`. Copie o `id` da conta.
4. **Importacoes → POST .../importacoes.** Envie `dados_exemplo/extrato_banco_aurora.ofx` em **Extrato** e `dados_exemplo/lancamentos_banco_aurora.xlsx` em **Lancamentos**.
5. Veja o resumo: 71 exatos, 18 prováveis, 10 alertas.
6. Envie os mesmos arquivos de novo: deve responder **409**.
7. Teste as rotas `conciliacoes`, `pendencias` e `alertas` com o id da importação.

### 5.3 Ver no banco
```powershell
docker exec -it conciliador-postgres psql -U conciliador -d conciliador -c "select tipo, count(*) from alertas group by tipo;"
```

## 6. Perguntas para estudo
1. Qual a diferença entre o EF Core e o Dapper? Por que usar os dois?
2. O que é uma migration? O que aconteceria se duas pessoas criassem migrations ao mesmo tempo?
3. Por que o índice único no banco é mais seguro que só checar no código antes de gravar?
4. O que é o hash SHA-256? Por que trocar o nome do arquivo não engana a checagem de extrato repetido?
5. Por que os testes usam um PostgreSQL de verdade (Testcontainers), e não um banco em memória?
6. Por que o motor falso nos testes da API? O que ele permite testar que o motor real não permite?
7. Qual a diferença entre os erros 400, 409, 422 e 503 desta API?
8. Por que a imagem Docker da API tem 2 etapas (`AS build` e depois `aspnet`)?
