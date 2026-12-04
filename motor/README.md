# Motor de conciliação (Python)

Serviço FastAPI que lê extratos e lançamentos e faz a conciliação.
As dependências são gerenciadas pelo **uv**, com versões travadas no `uv.lock`.

```powershell
python -m pip install uv          # uma vez só
uv sync                            # cria a .venv com as versões do uv.lock
uv run python -m pytest --cov      # testes
uv run ruff check .                # estilo e erros
uv run python -m uvicorn motor.app:app --reload --port 8000
```

Para adicionar uma biblioteca: `uv add nome` (ou `uv add --dev nome` para ferramentas de desenvolvimento).

Se o PowerShell não reconhecer `uv`, use `python -m uv` no lugar (ex.: `python -m uv sync`).

## Gerar os dados fictícios
```powershell
uv run python -m motor.ficticio --saida ../dados_exemplo
```

## Módulos
| Arquivo | Responsabilidade |
|---|---|
| `src/motor/dinheiro.py` | converter valores para centavos e de volta (nunca float) |
| `src/motor/texto.py` | normalizar descrições para comparação |
| `src/motor/leitores.py` | ler OFX, CSV e Excel para um formato único |
| `src/motor/conciliacao.py` | parear em 3 níveis e gerar os alertas |
| `src/motor/ficticio.py` | gerar dados fictícios com gabarito |
| `src/motor/app.py` | rotas `/saude` e `/conciliar` |
