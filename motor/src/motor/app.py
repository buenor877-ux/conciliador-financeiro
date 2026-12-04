
"""API do motor de conciliação."""

from typing import Annotated, Any

from fastapi import FastAPI, File, HTTPException, Query, UploadFile

from motor import __version__
from motor.conciliacao import Regras, conciliar
from motor.leitores import ArquivoInvalidoError, ler_extrato, ler_lancamentos

TAMANHO_MAXIMO = 10 * 1024 * 1024  # 10 MB por arquivo

app = FastAPI(
    title="Conciliador Financeiro — Motor",
    version=__version__,
    description="Lê extratos e lançamentos e faz a conciliação.",
)


@app.get("/saude")
def saude() -> dict[str, str]:
    """Diz se o serviço está no ar. Usado pelo Docker e pela API C#."""
    return {"status": "ok", "servico": "motor", "versao": __version__}


@app.post(
    "/conciliar",
    responses={
        413: {"description": "Arquivo maior que 10 MB"},
        422: {"description": "Arquivo em formato inválido"},
    },
)
async def rota_conciliar(
    extrato: Annotated[UploadFile, File(description="Extrato do banco (.ofx ou .csv)")],
    lancamentos: Annotated[UploadFile, File(description="Lançamentos (.xlsx ou .csv)")],
    dias_tolerancia: Annotated[int, Query(ge=0, le=15)] = 3,
    similaridade_minima: Annotated[float, Query(ge=0, le=100)] = 60.0,
) -> dict[str, Any]:
    """Concilia o extrato com os lançamentos e devolve pares, resumo e alertas."""
    conteudo_extrato = await _ler(extrato)
    conteudo_lancamentos = await _ler(lancamentos)
    try:
        tabela_extrato = ler_extrato(conteudo_extrato, extrato.filename or "")
        tabela_lancamentos = ler_lancamentos(conteudo_lancamentos, lancamentos.filename or "")
    except (ArquivoInvalidoError, ValueError) as erro:
        raise HTTPException(status_code=422, detail=str(erro)) from erro

    regras = Regras(dias_tolerancia=dias_tolerancia, similaridade_minima=similaridade_minima)
    return conciliar(tabela_extrato, tabela_lancamentos, regras).para_json()


async def _ler(arquivo: UploadFile) -> bytes:
    conteudo = await arquivo.read(TAMANHO_MAXIMO + 1)
    if len(conteudo) > TAMANHO_MAXIMO:
        raise HTTPException(status_code=413, detail=f"{arquivo.filename}: maior que 10 MB.")
    return conteudo
