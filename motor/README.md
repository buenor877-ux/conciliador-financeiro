# Motor de conciliação (Python)

Serviço FastAPI que lê extratos e lançamentos e faz a conciliação.

```powershell
python -m venv .venv
.venv\Scripts\python -m pip install -e ".[dev]"
.venv\Scripts\python -m pytest
.venv\Scripts\python -m uvicorn motor.app:app --reload --port 8000
```
