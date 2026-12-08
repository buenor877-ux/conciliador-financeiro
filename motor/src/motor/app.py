"""API do motor de conciliação."""

from dataclasses import asdict
from typing import Annotated, Any

from fastapi import FastAPI, File, HTTPException, Query, Response, UploadFile
from pydantic import BaseModel, Field

from motor import __version__
from motor.assistente import (
    AssistenteNaoConfigurado,
    Divergencia,
    FalhaNaIA,
    explicar,
)
from motor.categorias import Exemplo, LinhaSemCategoria, sugerir
from motor.conciliacao import Regras, conciliar_arquivos
from motor.fechamento import Fechamento, gerar_planilha

TAMANHO_MAXIMO = 10 * 1024 * 1024  # 10 MB por arquivo

app = FastAPI(
    title="Conciliador Financeiro — Motor",
    version=__version__,
    description="Lê extratos, concilia, sugere categorias, explica e monta a planilha.",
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
    regras = Regras(dias_tolerancia=dias_tolerancia, similaridade_minima=similaridade_minima)
    try:
        return conciliar_arquivos(
            extrato.filename or "",
            conteudo_extrato,
            lancamentos.filename or "",
            conteudo_lancamentos,
            regras,
        )
    except ValueError as erro:
        raise HTTPException(status_code=422, detail=str(erro)) from erro


class ExemploCorrigido(BaseModel):
    descricao: str = Field(max_length=500)
    entrada: bool
    categoria: str = Field(max_length=60)


class LinhaParaCategorizar(BaseModel):
    id: str = Field(max_length=60)
    descricao: str = Field(max_length=500)
    entrada: bool


class PedidoDeCategorias(BaseModel):
    exemplos: list[ExemploCorrigido] = Field(max_length=10_000)
    linhas: list[LinhaParaCategorizar] = Field(max_length=250_000)


@app.post("/categorizar")
def rota_categorizar(pedido: PedidoDeCategorias) -> dict[str, list[dict[str, Any]]]:
    """Sugere a categoria das linhas a partir das correções enviadas (RF10)."""
    sugestoes = sugerir(
        [Exemplo(e.descricao, e.entrada, e.categoria) for e in pedido.exemplos],
        [LinhaSemCategoria(x.id, x.descricao, x.entrada) for x in pedido.linhas],
    )
    return {"sugestoes": [asdict(s) for s in sugestoes]}


@app.post("/fechamento/excel", response_class=Response)
def rota_fechamento_excel(fechamento: Fechamento) -> Response:
    """Monta a planilha do fechamento do mês (RF11)."""
    return Response(
        content=gerar_planilha(fechamento),
        media_type="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    )


@app.post(
    "/explicar",
    responses={
        502: {"description": "A IA não respondeu"},
        503: {"description": "Assistente sem a chave do Gemini"},
    },
)
def rota_explicar(divergencia: Divergencia) -> dict[str, Any]:
    """Explica uma divergência em português, sem mandar dados pessoais para a IA (RF17)."""
    try:
        return asdict(explicar(divergencia))
    except AssistenteNaoConfigurado as erro:
        raise HTTPException(
            status_code=503,
            detail="O assistente não está configurado: falta a GEMINI_API_KEY no .env.",
        ) from erro
    except FalhaNaIA as erro:
        raise HTTPException(
            status_code=502, detail="A IA não respondeu. Tente de novo em alguns minutos."
        ) from erro


async def _ler(arquivo: UploadFile) -> bytes:
    conteudo = await arquivo.read(TAMANHO_MAXIMO + 1)
    if len(conteudo) > TAMANHO_MAXIMO:
        raise HTTPException(status_code=413, detail=f"{arquivo.filename}: maior que 10 MB.")
    return conteudo
