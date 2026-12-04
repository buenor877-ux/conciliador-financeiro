# Relatório 01. Fundação

- **Data:** 04/12/2026
- **Branch:** `marco-1/fundacao`
- **Marco:** 1

## 1. O que foi feito
- `.gitignore`: ignora arquivos gerados do .NET (`bin/`, `obj/`), do Python (`.venv/`, `__pycache__/`) e o `.env`.
- `docker-compose.yml` + `.env.example`: PostgreSQL 17 rodando em container.
- `motor/`: projeto Python com FastAPI, rota `GET /saude` e 1 teste.
- `api/` + `Conciliador.slnx`: solução .NET com a API (Controllers), rota `GET /saude` e 1 teste de integração xUnit.
- `.github/workflows/ci.yml`: CI com 2 jobs (Python e C#).
- `.github/workflows/sonarcloud.yml`: análise do SonarCloud. **Falta ativar** (passo seu).
- `scripts/testar_api.ps1`: roda os testes do C# dentro de um container.

## 2. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| Docker Compose | Arquivo que descreve e sobe vários containers | Subir o PostgreSQL com 1 comando | `docker-compose.yml` |
| `.env` | Arquivo de variáveis de ambiente | Guardar usuário e senha fora do código | `.env.example` (modelo) |
| healthcheck | Teste que o Docker roda no container | Saber quando o banco está pronto | `docker-compose.yml` |
| pyproject.toml | Arquivo padrão de projeto Python | Dependências, Ruff, pytest e cobertura num lugar só | `motor/pyproject.toml` |
| Layout `src/` | Código em `src/motor/`, testes em `tests/` | Testar o pacote instalado, não arquivos soltos | `motor/src/motor/` |
| FastAPI | Framework de API em Python | Expor o motor por HTTP | `motor/src/motor/app.py` |
| pytest-cov | Mede cobertura de testes | Saber quanto do código os testes executam | CI e Sonar |
| Solução .NET (`.slnx`) | Arquivo que agrupa projetos C# | Compilar e testar API e testes juntos | `Conciliador.slnx` |
| Controller | Classe que recebe requisições HTTP | `SaudeController` responde `/saude` | `api/Conciliador.Api/Controllers/` |
| `record` | Tipo do C# para dados imutáveis | `RespostaSaude(Status, Servico)` | `SaudeController.cs` |
| WebApplicationFactory | Sobe a API inteira em memória no teste | Teste de integração sem abrir porta | `SaudeControllerTests.cs` |
| dotnet format | Formatador oficial do C# | Padronizar o código; o CI reprova se estiver fora | CI |
| GitHub Actions | Robô que roda a cada push e PR | Testar as duas linguagens automaticamente | `.github/workflows/` |
| SonarCloud | Revisor automático de código | Bugs, vulnerabilidades e cobertura | `.github/workflows/sonarcloud.yml` |

## 3. Decisões
- **Testes do C# em container no seu Windows.** O Controle Inteligente de Aplicativos (Smart App Control) está ligado e bloqueia DLLs recém-compiladas. Desligar essa proteção **não tem volta** sem reinstalar o Windows. Então os testes rodam num container Linux (`scripts/testar_api.ps1`). No GitHub (Linux) roda normal.
- **Senha só no `.env`.** O `docker-compose.yml` exige as variáveis e para com erro se faltarem. Nenhuma senha fica no código.
- **PostgreSQL 17**, não o 18: o 18 mudou a pasta de dados no container e quebra exemplos comuns. Atualizar depois é simples.
- **`httpx2` no lugar de `httpx`:** a versão nova do FastAPI avisa que o `httpx` está obsoleto para testes.
- **Pacote de teste fixado em 10.0.12:** o NuGet já oferece a versão 11 (do .NET 11), que não funciona no .NET 10.
- **Sonar em workflow separado:** se o `SONAR_TOKEN` não existir, ele só avisa e não quebra o CI.
- **Rota `/saude` nos dois serviços:** é o padrão de mercado (health check), usado por Docker, nuvem e monitoramento.

## 3.1 Primeira análise do SonarCloud (e o que mudou por causa dela)
A primeira análise reprovou no **portão de qualidade**: nota de segurança **C** (exigido: A). Cobertura: 100%. Bugs: 0.

| Apontamento do Sonar | O que significa | Correção |
|---|---|---|
| Dependências sem versões travadas (`pip install` sem lockfile) | Cada execução do CI pode baixar uma versão diferente de uma biblioteca, inclusive uma versão maliciosa publicada depois | **uv + `uv.lock`**: as versões exatas e os hashes ficam gravados; o CI usa `uv sync --locked` |
| Instalação que pode executar scripts de setup (`pip install` sem `--only-binary`) | Instalar a partir do código-fonte roda scripts de terceiros na máquina | `uv sync --no-build`: só aceita pacotes já compilados (wheels) |
| Action de terceiro fixada por etiqueta (`setup-uv@v7`) | A etiqueta pode ser movida pelo dono para outro código; o hash do commit não muda nunca | fixada pelo hash do commit, com a versão em comentário (`# v7.6.0`) |
| `public partial class Program;` desnecessário | No .NET 10 a classe `Program` já é pública para os testes | linha removida |
| `app.Run()` → `await app.RunAsync()` | Em código assíncrono, usar a versão assíncrona | trocado |

Tecnologia nova desta correção:
- **uv**: gerenciador de pacotes e ambientes Python (substitui `pip` + `venv`). Gera o `uv.lock`, que é o "retrato" exato de todas as dependências.
- **`[dependency-groups]`**: padrão novo do Python (PEP 735) para dependências de desenvolvimento.
- **`package = false`**: o motor é um serviço, não uma biblioteca; não precisa ser "instalado". O pytest acha o código por `pythonpath = ["src"]`.

## 4. Como conferir
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
docker compose ps
```
Deve mostrar `conciliador-postgres` com `healthy`.

```powershell
python -m pip install uv
cd motor
uv sync
uv run pytest --cov
```
Deve mostrar `1 passed` e 100% de cobertura.

```powershell
cd ..
.\scripts\testar_api.ps1
```
Deve terminar com `Passed! - Failed: 0, Passed: 1`.

## 5. Perguntas para estudo
1. Por que o `.env` fica fora do Git, mas o `.env.example` vai para o GitHub?
2. Qual a diferença entre o teste do Python (`TestClient`) e o do C# (`WebApplicationFactory`)? O que os dois têm em comum?
3. O que o `healthcheck` do PostgreSQL resolve? O que aconteceria se a API tentasse conectar antes do banco ficar pronto?
4. Por que existem dois workflows (`ci.yml` e `sonarcloud.yml`) em vez de um só?
5. No `pyproject.toml`, o que diferencia `dependencies` de `[dependency-groups] dev`?
6. Por que um lockfile (`uv.lock`) deixa o projeto mais seguro? O que poderia acontecer sem ele?
