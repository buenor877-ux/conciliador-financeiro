"""Leitura de extratos (OFX e CSV) e de lançamentos (Excel e CSV).

Todo leitor devolve um DataFrame com o mesmo formato (ESQUEMA):
    id        texto    identificador da linha
    data      data     data do movimento
    valor     inteiro  em centavos; positivo = entrada, negativo = saída
    descricao texto    como veio no arquivo
"""

import io
import re
import unicodedata
from datetime import date

import polars as pl

from motor.dinheiro import para_centavos

ESQUEMA = {"id": pl.String, "data": pl.Date, "valor": pl.Int64, "descricao": pl.String}


class ArquivoInvalidoError(ValueError):
    """O arquivo não está no formato esperado."""


# ---------------------------------------------------------------- OFX


def ler_ofx(conteudo: bytes) -> pl.DataFrame:
    """Lê um extrato OFX (versão 1, SGML, o formato dos bancos brasileiros).

    Leitor próprio, por dois motivos (ADR 0015):
    - usa a **data local do banco** (os 8 primeiros dígitos de DTPOSTED),
      sem converter fuso horário;
    - tolera as variações comuns: tags sem fechamento e codificação Windows-1252.
    """
    texto = _decodificar_ofx(conteudo)
    blocos = re.findall(r"<STMTTRN>(.*?)(?:</STMTTRN>|(?=<STMTTRN>)|</BANKTRANLIST>)", texto, re.S)
    if not blocos:
        raise ArquivoInvalidoError("Nenhuma transação (<STMTTRN>) encontrada no OFX.")
    linhas = [_transacao_ofx(bloco, numero) for numero, bloco in enumerate(blocos, start=1)]
    return _sem_ids_repetidos(pl.DataFrame(linhas, schema=ESQUEMA, orient="row"))


def _decodificar_ofx(conteudo: bytes) -> str:
    cabecalho = conteudo[:400].decode("ascii", "ignore").upper()
    if "CHARSET:1252" in cabecalho or "ENCODING:USASCII" in cabecalho:
        return conteudo.decode("cp1252", "replace")
    return conteudo.decode("utf-8", "replace")


def _tag(bloco: str, nome: str) -> str | None:
    achado = re.search(rf"<{nome}>([^<\r\n]*)", bloco)
    return achado.group(1).strip() if achado else None


def _transacao_ofx(bloco: str, numero: int) -> tuple[str, date, int, str]:
    data_texto = _tag(bloco, "DTPOSTED")
    valor_texto = _tag(bloco, "TRNAMT")
    if not data_texto or not valor_texto:
        raise ArquivoInvalidoError(f"Transação {numero} do OFX sem DTPOSTED ou TRNAMT.")
    data = date(int(data_texto[0:4]), int(data_texto[4:6]), int(data_texto[6:8]))
    descricao = _tag(bloco, "MEMO") or _tag(bloco, "NAME") or ""
    identificador = _tag(bloco, "FITID") or f"E{numero}"
    return identificador, data, para_centavos(valor_texto), descricao


# ---------------------------------------------------------------- CSV e Excel


def ler_extrato_csv(conteudo: bytes) -> pl.DataFrame:
    """Lê um extrato CSV no layout documentado em docs/05_formatos.md."""
    tabela = _ler_csv_texto(conteudo)
    return _padronizar(tabela, prefixo_id="E")


def ler_lancamentos(conteudo: bytes, nome_arquivo: str) -> pl.DataFrame:
    """Lê os lançamentos do financeiro em Excel (.xlsx) ou CSV."""
    if nome_arquivo.lower().endswith((".xlsx", ".xls")):
        tabela = pl.read_excel(io.BytesIO(conteudo))
    elif nome_arquivo.lower().endswith(".csv"):
        tabela = _ler_csv_texto(conteudo)
    else:
        raise ArquivoInvalidoError("Lançamentos devem estar em .xlsx ou .csv.")
    return _padronizar(tabela, prefixo_id="L")


def ler_extrato(conteudo: bytes, nome_arquivo: str) -> pl.DataFrame:
    """Escolhe o leitor de extrato pela extensão do arquivo."""
    nome = nome_arquivo.lower()
    if nome.endswith(".ofx"):
        return ler_ofx(conteudo)
    if nome.endswith(".csv"):
        return ler_extrato_csv(conteudo)
    raise ArquivoInvalidoError("O extrato deve estar em .ofx ou .csv.")


def _ler_csv_texto(conteudo: bytes) -> pl.DataFrame:
    try:
        texto = conteudo.decode("utf-8-sig")
    except UnicodeDecodeError:
        texto = conteudo.decode("cp1252")
    separador = ";" if texto.split("\n", 1)[0].count(";") else ","
    return pl.read_csv(io.StringIO(texto), separator=separador, infer_schema=False)


def _nome_coluna(nome: str) -> str:
    sem_acento = unicodedata.normalize("NFKD", nome).encode("ascii", "ignore").decode()
    return sem_acento.strip().lower()


def _padronizar(tabela: pl.DataFrame, prefixo_id: str) -> pl.DataFrame:
    tabela = tabela.rename({c: _nome_coluna(c) for c in tabela.columns})
    faltando = {"data", "descricao", "valor"} - set(tabela.columns)
    if faltando:
        raise ArquivoInvalidoError(f"Colunas obrigatórias ausentes: {sorted(faltando)}")
    if "id" not in tabela.columns:
        tabela = tabela.with_columns(
            (pl.lit(prefixo_id) + (pl.int_range(pl.len()) + 1).cast(pl.String)).alias("id")
        )
    return _sem_ids_repetidos(
        tabela.select(
            pl.col("id").cast(pl.String),
            _coluna_data(tabela.schema["data"]),
            pl.col("valor").map_elements(para_centavos, return_dtype=pl.Int64),
            pl.col("descricao").cast(pl.String).fill_null(""),
        )
    )


def _sem_ids_repetidos(tabela: pl.DataFrame) -> pl.DataFrame:
    """O id identifica a linha no resultado e no banco: não pode se repetir."""
    repetidos = tabela.filter(pl.col("id").is_duplicated())["id"].unique().sort().to_list()
    if repetidos:
        raise ArquivoInvalidoError(f"Ids repetidos no arquivo: {repetidos[:5]}")
    return tabela


def _coluna_data(tipo: pl.DataType) -> pl.Expr:
    if tipo == pl.Date:
        return pl.col("data")
    if tipo == pl.Datetime:
        return pl.col("data").dt.date()
    return pl.col("data").str.strip_chars().str.to_date("%d/%m/%Y")
