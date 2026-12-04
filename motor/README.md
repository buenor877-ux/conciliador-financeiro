# Motor de conciliação (Python)

Serviço FastAPI que lê extratos e lançamentos e faz a conciliação.
As dependências são gerenciadas pelo **uv**, com versões travadas no `uv.lock`.

```powershell
python -m pip install uv          # uma vez só
uv sync                            # cria a .venv com as versões do uv.lock
uv run pytest --cov                # testes
uv run ruff check .                # estilo e erros
uv run uvicorn motor.app:app --app-dir src --reload --port 8000
```

Para adicionar uma biblioteca: `uv add nome` (ou `uv add --dev nome` para ferramentas de desenvolvimento).
