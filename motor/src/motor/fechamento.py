"""Monta a planilha do fechamento mensal (RF11).

A API calcula os números; aqui eles só viram um .xlsx. A planilha é escrita em modo
de gravação (``write_only``), que não guarda as linhas todas na memória.
"""

from collections.abc import Iterable
from datetime import date
from decimal import Decimal
from io import BytesIO

from openpyxl import Workbook
from openpyxl.cell import WriteOnlyCell
from openpyxl.cell.cell import ILLEGAL_CHARACTERS_RE
from openpyxl.styles import Font
from openpyxl.utils import get_column_letter
from openpyxl.worksheet._write_only import WriteOnlyWorksheet
from pydantic import BaseModel, Field

FORMATO_DE_DINHEIRO = "#,##0.00;-#,##0.00"
MAXIMO_DE_LINHAS = 250_000

NEGRITO = Font(bold=True)


class Totais(BaseModel):
    linhas: int
    entradas: Decimal
    saidas: Decimal
    resultado: Decimal
    conciliadas: int
    a_confirmar: int
    sem_par_extrato: int
    sem_par_lancamentos: int
    alertas: int


class Conta(BaseModel):
    conta: str
    linhas: int
    entradas: Decimal
    saidas: Decimal
    sem_par: int


class Categoria(BaseModel):
    categoria: str
    linhas: int
    entradas: Decimal
    saidas: Decimal
    sugeridas: int


class Movimento(BaseModel):
    data: date
    conta: str
    descricao: str
    valor: Decimal
    situacao: str
    categoria: str | None = None
    origem: str | None = None
    lancamento: str | None = None


class Lancamento(BaseModel):
    data: date
    conta: str
    descricao: str
    valor: Decimal


class Alerta(BaseModel):
    tipo: str
    data: date
    conta: str
    descricao: str
    valor: Decimal
    mensagem: str


class Fechamento(BaseModel):
    empresa: str
    cnpj: str
    mes: str = Field(pattern=r"^\d{4}-\d{2}$")
    gerado_em: str
    resumo: Totais
    contas: list[Conta] = Field(max_length=1_000)
    categorias: list[Categoria] = Field(max_length=1_000)
    movimentos: list[Movimento] = Field(max_length=MAXIMO_DE_LINHAS)
    lancamentos_sem_par: list[Lancamento] = Field(max_length=MAXIMO_DE_LINHAS)
    alertas: list[Alerta] = Field(max_length=MAXIMO_DE_LINHAS)


def gerar_planilha(fechamento: Fechamento) -> bytes:
    """Devolve o .xlsx com as abas Resumo, Extrato, Financeiro sem par e Alertas."""
    pasta = Workbook(write_only=True)
    _aba_resumo(pasta.create_sheet("Resumo"), fechamento)
    _aba_de_lista(
        pasta.create_sheet("Extrato"),
        [
            ("Data", 12),
            ("Conta", 32),
            ("Descrição", 50),
            ("Valor", 16),
            ("Situação", 14),
            ("Categoria", 24),
            ("Origem da categoria", 20),
            ("Par no financeiro", 50),
        ],
        (
            [m.data, m.conta, m.descricao, m.valor, m.situacao, m.categoria, m.origem, m.lancamento]
            for m in fechamento.movimentos
        ),
    )
    _aba_de_lista(
        pasta.create_sheet("Financeiro sem par"),
        [("Data", 12), ("Conta", 32), ("Descrição", 50), ("Valor", 16)],
        ([x.data, x.conta, x.descricao, x.valor] for x in fechamento.lancamentos_sem_par),
    )
    _aba_de_lista(
        pasta.create_sheet("Alertas"),
        [
            ("Tipo", 18),
            ("Data", 12),
            ("Conta", 32),
            ("Descrição", 50),
            ("Valor", 16),
            ("O que aconteceu", 70),
        ],
        ([a.tipo, a.data, a.conta, a.descricao, a.valor, a.mensagem] for a in fechamento.alertas),
    )

    saida = BytesIO()
    pasta.save(saida)
    return saida.getvalue()


def _aba_resumo(aba: WriteOnlyWorksheet, f: Fechamento) -> None:
    _larguras(aba, [34, 18, 18, 18, 14])
    resumo = f.resumo

    def linha(*valores: object, negrito: bool = False) -> None:
        aba.append([_celula(aba, valor, negrito) for valor in valores])

    linha("Fechamento", f.mes, negrito=True)
    linha("Empresa", f.empresa)
    linha("CNPJ", f.cnpj)
    linha("Gerado em (Brasília)", f.gerado_em)
    linha()
    linha("Linhas no extrato", resumo.linhas)
    linha("Entradas", resumo.entradas)
    linha("Saídas", resumo.saidas)
    linha("Resultado do mês", resumo.resultado, negrito=True)
    linha("Conciliadas", resumo.conciliadas)
    linha("A confirmar", resumo.a_confirmar)
    linha("Sem par no extrato", resumo.sem_par_extrato)
    linha("Sem par no financeiro", resumo.sem_par_lancamentos)
    linha("Duplicidades e divergências", resumo.alertas)

    linha()
    linha("Conta", "Linhas", "Entradas", "Saídas", "Sem par", negrito=True)
    for c in f.contas:
        linha(c.conta, c.linhas, c.entradas, c.saidas, c.sem_par)

    linha()
    linha("Categoria", "Linhas", "Entradas", "Saídas", "Sugeridas", negrito=True)
    for c in f.categorias:
        linha(c.categoria, c.linhas, c.entradas, c.saidas, c.sugeridas)


def _aba_de_lista(
    aba: WriteOnlyWorksheet, colunas: list[tuple[str, int]], linhas: Iterable[list[object]]
) -> None:
    _larguras(aba, [largura for _, largura in colunas])
    aba.freeze_panes = "A2"
    aba.append([_celula(aba, titulo, negrito=True) for titulo, _ in colunas])
    total = 1
    for valores in linhas:
        aba.append([_celula(aba, valor) for valor in valores])
        total += 1
    aba.auto_filter.ref = f"A1:{get_column_letter(len(colunas))}{total}"


def _larguras(aba: WriteOnlyWorksheet, larguras: list[int]) -> None:
    for numero, largura in enumerate(larguras, start=1):
        aba.column_dimensions[get_column_letter(numero)].width = largura


def _celula(aba: WriteOnlyWorksheet, valor: object, negrito: bool = False) -> WriteOnlyCell:
    """Cria a célula. Texto é sempre texto, nunca fórmula.

    As descrições vêm de arquivos de fora. Sem isto, uma descrição começando com ``=``
    viraria uma fórmula executada ao abrir a planilha (injeção de fórmula).
    """
    if isinstance(valor, str):
        celula = WriteOnlyCell(aba, value=ILLEGAL_CHARACTERS_RE.sub("", valor))
        celula.data_type = "s"
    else:
        celula = WriteOnlyCell(aba, value=valor)
        if isinstance(valor, Decimal):
            celula.number_format = FORMATO_DE_DINHEIRO
        elif isinstance(valor, date):
            celula.number_format = "DD/MM/YYYY"
    if negrito:
        celula.font = NEGRITO
    return celula
