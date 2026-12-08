# Roda os testes do motor (Python) e o Ruff dentro de um container Linux.
# Motivo: o Controle Inteligente de Aplicativos (Smart App Control) do Windows
# bloqueia algumas DLLs das bibliotecas (ex.: a que lê Excel).
#
# Uso (na pasta do projeto):  .\scripts\testar_motor.ps1

$raiz = Split-Path -Parent $PSScriptRoot
# O Git pode gravar este arquivo com quebra de linha do Windows; o sh do container não aceita.
$comandos = @'
mkdir -p /work/motor && cd /src &&
tar --exclude=.venv --exclude=__pycache__ --exclude=.pytest_cache --exclude=.ruff_cache -cf - . | tar -xf - -C /work/motor &&
cd /work/motor && uv sync --locked --no-build &&
uv run --no-sync ruff check && uv run --no-sync ruff format --check &&
uv run --no-sync pytest --cov=motor --cov-report=term
'@ -replace "`r", ""

docker run --rm `
    -v "${raiz}/motor:/src:ro" `
    -v "${raiz}/dados_exemplo:/work/dados_exemplo:ro" `
    -v "${raiz}/demo:/work/demo:ro" `
    -v conciliador-uv:/root/.cache/uv `
    ghcr.io/astral-sh/uv:python3.14-trixie-slim sh -c $comandos
