"""Ponto de entrada da API do motor."""

from fastapi import FastAPI

from motor import __version__

app = FastAPI(
    title="Conciliador Financeiro — Motor",
    version=__version__,
    description="Lê extratos e lançamentos e faz a conciliação.",
)


@app.get("/saude")
def saude() -> dict[str, str]:
    """Diz se o serviço está no ar. Usado pelo Docker e pela API C#."""
    return {"status": "ok", "servico": "motor", "versao": __version__}
