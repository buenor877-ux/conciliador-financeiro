"""Gerador de dados fictícios para testes e demonstração (ADR 0013).

Gera, para 3 bancos fictícios, um extrato (OFX ou CSV) e a planilha de
lançamentos do financeiro do mesmo mês, com problemas colocados de propósito:
datas de compensação diferentes, pagamentos em duplicidade, tarifas não
lançadas, recebimentos que não ocorreram e valores divergentes.

Uso:
    uv run python -m motor.ficticio --saida ../dados_exemplo
    uv run python -m motor.ficticio --saida ../dados_exemplo --grande 50000
"""

import argparse
import csv
import io
import random
import tempfile
from dataclasses import dataclass
from datetime import date, timedelta
from pathlib import Path

import polars as pl
import xlsxwriter
from faker import Faker

from motor.dinheiro import formatar
from motor.leitores import ESQUEMA

ANO, MES = 2026, 11


@dataclass(frozen=True)
class Banco:
    nome: str
    arquivo: str
    formato: str  # "ofx" ou "csv"
    recebido: str  # modelo da descrição de um recebimento no extrato
    enviado: str  # modelo da descrição de um pagamento no extrato


BANCOS = (
    Banco("Banco Aurora", "banco_aurora", "ofx", "PIX REC {nome}", "PIX ENV {nome}"),
    Banco(
        "Banco Horizonte", "banco_horizonte", "ofx", "TRANSF PIX RECEBIDA {nome}", "PAGTO {nome}"
    ),
    Banco(
        "Banco Litoral", "banco_litoral", "csv", "Pix recebido de {nome}", "Pix enviado para {nome}"
    ),
)

TARIFAS = ("TARIFA PACOTE SERVICOS", "TAR TED ENVIADA", "IOF", "TARIFA EMISSAO BOLETO")


@dataclass
class Linha:
    data: date
    valor: int  # centavos
    descricao: str
    id: str = ""
    par: "Linha | None" = None  # no extrato: o lançamento verdadeiro (gabarito)


@dataclass
class Gabarito:
    """O que foi colocado de propósito: os testes conferem se o motor encontra."""

    duplicidades: int = 0
    tarifas: int = 0
    nao_ocorridos: int = 0
    divergentes: int = 0


class GeradorDeMes:
    def __init__(self, banco: Banco, semente: int) -> None:
        self.banco = banco
        self.rnd = random.Random(semente)
        self.fake = Faker("pt_BR")
        self.fake.seed_instance(semente)
        self.extrato: list[Linha] = []
        self.lancamentos: list[Linha] = []
        self.gabarito = Gabarito()

    # ------------------------------------------------ eventos normais

    def _dia(self) -> date:
        return date(ANO, MES, self.rnd.randint(1, 26))

    def _compensacao(self, data: date) -> date:
        """75% compensa no mesmo dia; 25% de 1 a 3 dias depois."""
        return data if self.rnd.random() < 0.75 else data + timedelta(self.rnd.randint(1, 3))

    def _evento(self, data: date, valor: int, lancado: str, no_extrato: str) -> None:
        lancamento = Linha(data, valor, lancado)
        self.lancamentos.append(lancamento)
        self.extrato.append(Linha(self._compensacao(data), valor, no_extrato, par=lancamento))

    def recebimentos(self, quantidade: int) -> None:
        for _ in range(quantidade):
            nome = self.fake.name()
            valor = self.rnd.randint(150_00, 5_000_00)
            nf = self.rnd.randint(100, 999)
            texto_banco = self.banco.recebido.format(nome=_abreviar(nome))
            if self.rnd.random() < 0.3:
                texto_banco += f" {self.fake.cpf()}"
            self._evento(self._dia(), valor, f"Recebimento cliente {nome} - NF {nf}", texto_banco)

    def pagamentos(self, quantidade: int) -> None:
        for _ in range(quantidade):
            empresa = self.fake.company()
            valor = -self.rnd.randint(80_00, 8_000_00)
            texto_banco = self.banco.enviado.format(nome=empresa.upper()[:30])
            self._evento(self._dia(), valor, f"Pagamento fornecedor {empresa}", texto_banco)

    def despesas_fixas(self) -> None:
        fixas = [
            (5, -3_500_00, "Aluguel sala comercial", "ALUGUEL SALA COMERCIAL"),
            (10, -489_90, "Energia elétrica", "ENERGIA ELETRICA"),
            (12, -199_90, "Internet fibra", "INTERNET FIBRA"),
            (20, -1_250_00, "DAS Simples Nacional", "DAS SIMPLES NACIONAL"),
        ]
        for dia, valor, lancado, banco in fixas:
            self._evento(date(ANO, MES, dia), valor, lancado, self.banco.enviado.format(nome=banco))
        for _ in range(5):
            nome = self.fake.name()
            salario = -self.rnd.randint(2_000_00, 6_000_00)
            texto_banco = self.banco.enviado.format(nome=_abreviar(nome))
            self._evento(date(ANO, MES, 5), salario, f"Salário {nome}", texto_banco)

    # ------------------------------------------------ problemas de propósito

    def problemas(self) -> None:
        pagamentos = [linha for linha in self.extrato if linha.valor < 0]
        for original in self.rnd.sample(pagamentos, 2):
            copia = Linha(original.data + timedelta(1), original.valor, original.descricao)
            self.extrato.append(copia)
            self.gabarito.duplicidades += 1

        for tarifa in TARIFAS:
            self.extrato.append(Linha(self._dia(), -self.rnd.randint(5_00, 60_00), tarifa))
            self.gabarito.tarifas += 1

        for _ in range(3):
            nome = self.fake.name()
            valor = self.rnd.randint(200_00, 3_000_00)
            descricao = f"Recebimento cliente {nome} - NF {self.rnd.randint(100, 999)}"
            self.lancamentos.append(Linha(self._dia(), valor, descricao))
            self.gabarito.nao_ocorridos += 1

        empresa = self.fake.company()
        valor = -self.rnd.randint(500_00, 2_000_00)
        data = self._dia()
        self.lancamentos.append(Linha(data, valor, f"Pagamento fornecedor {empresa}"))
        texto_banco = self.banco.enviado.format(nome=empresa.upper()[:30])
        self.extrato.append(Linha(data, valor - self.rnd.randint(1_00, 30_00), texto_banco))
        self.gabarito.divergentes += 1

    def gerar(self, recebimentos: int = 50, pagamentos: int = 30) -> "GeradorDeMes":
        self.recebimentos(recebimentos)
        self.pagamentos(pagamentos)
        self.despesas_fixas()
        self.problemas()
        self.extrato.sort(key=lambda linha: linha.data)
        self.lancamentos.sort(key=lambda linha: linha.data)
        prefixo = self.banco.arquivo[6:9].upper()
        for numero, linha in enumerate(self.extrato, start=1):
            linha.id = f"{prefixo}{numero:05d}"
        for numero, linha in enumerate(self.lancamentos, start=1):
            linha.id = f"L{numero:04d}"
        return self

    def pares_verdadeiros(self) -> dict[str, str]:
        """Gabarito: id do movimento do extrato -> id do lançamento verdadeiro."""
        return {linha.id: linha.par.id for linha in self.extrato if linha.par}

    def tabelas(self) -> tuple[pl.DataFrame, pl.DataFrame]:
        """Extrato e lançamentos já no formato do motor, sem passar por arquivo."""
        return _tabela(self.extrato), _tabela(self.lancamentos)


def _tabela(linhas: list[Linha]) -> pl.DataFrame:
    return pl.DataFrame(
        [(linha.id, linha.data, linha.valor, linha.descricao) for linha in linhas],
        schema=ESQUEMA,
        orient="row",
    )


def _abreviar(nome: str) -> str:
    """Como os bancos mostram: 'Maria Silva Souza' -> 'MARIA S SOUZA', sem títulos."""
    partes = [p for p in nome.upper().split() if not p.endswith(".")]
    if len(partes) > 2:
        partes[1] = partes[1][0]
    return " ".join(partes)[:30]


# ---------------------------------------------------------------- escrita


def extrato_ofx(linhas: list[Linha]) -> bytes:
    transacoes = "".join(
        f"<STMTTRN>\n<TRNTYPE>{'CREDIT' if linha.valor > 0 else 'DEBIT'}\n"
        f"<DTPOSTED>{linha.data:%Y%m%d}120000[-3:BRT]\n<TRNAMT>{formatar(linha.valor)}\n"
        f"<FITID>{linha.id}\n<MEMO>{linha.descricao}\n</STMTTRN>\n"
        for linha in linhas
    )
    texto = (
        "OFXHEADER:100\nDATA:OFXSGML\nVERSION:102\nSECURITY:NONE\nENCODING:USASCII\n"
        "CHARSET:1252\nCOMPRESSION:NONE\nOLDFILEUID:NONE\nNEWFILEUID:NONE\n\n"
        "<OFX>\n<BANKMSGSRSV1><STMTTRNRS><STMTRS><CURDEF>BRL\n"
        "<BANKACCTFROM><BANKID>999<ACCTID>00000-0<ACCTTYPE>CHECKING</BANKACCTFROM>\n"
        f"<BANKTRANLIST><DTSTART>{ANO}{MES:02d}01<DTEND>{ANO}{MES:02d}30\n"
        f"{transacoes}</BANKTRANLIST>\n</STMTRS></STMTTRNRS></BANKMSGSRSV1>\n</OFX>\n"
    )
    return texto.encode("cp1252", "replace")


def _valor_br(centavos: int) -> str:
    inteiro, decimal = formatar(abs(centavos)).split(".")
    inteiro = f"{int(inteiro):,}".replace(",", ".")
    return f"{'-' if centavos < 0 else ''}{inteiro},{decimal}"


def extrato_csv(linhas: list[Linha]) -> bytes:
    saida = io.StringIO()
    escritor = csv.writer(saida, delimiter=";", lineterminator="\n")
    escritor.writerow(["data", "descricao", "valor"])
    for linha in linhas:
        escritor.writerow([f"{linha.data:%d/%m/%Y}", linha.descricao, _valor_br(linha.valor)])
    return saida.getvalue().encode("utf-8")


def lancamentos_xlsx(linhas: list[Linha], caminho: Path) -> None:
    with xlsxwriter.Workbook(caminho) as planilha:
        aba = planilha.add_worksheet("Lançamentos")
        data_fmt = planilha.add_format({"num_format": "dd/mm/yyyy"})
        dinheiro_fmt = planilha.add_format({"num_format": "#,##0.00"})
        for coluna, titulo in enumerate(["ID", "Data", "Descrição", "Valor"]):
            aba.write(0, coluna, titulo)
        for numero, linha in enumerate(linhas, start=1):
            aba.write(numero, 0, linha.id)
            aba.write_datetime(numero, 1, linha.data, data_fmt)
            aba.write(numero, 2, linha.descricao)
            aba.write_number(numero, 3, linha.valor / 100, dinheiro_fmt)
        aba.set_column(1, 1, 12)
        aba.set_column(2, 2, 55)
        aba.set_column(3, 3, 14)


def gerar_tudo(pasta: Path, semente: int = 2026) -> dict[str, Gabarito]:
    pasta.mkdir(parents=True, exist_ok=True)
    gabaritos = {}
    for numero, banco in enumerate(BANCOS):
        mes = GeradorDeMes(banco, semente + numero).gerar()
        if banco.formato == "ofx":
            (pasta / f"extrato_{banco.arquivo}.ofx").write_bytes(extrato_ofx(mes.extrato))
        else:
            (pasta / f"extrato_{banco.arquivo}.csv").write_bytes(extrato_csv(mes.extrato))
        lancamentos_xlsx(mes.lancamentos, pasta / f"lancamentos_{banco.arquivo}.xlsx")
        gabaritos[banco.arquivo] = mes.gabarito
    return gabaritos


def gerar_grande(pasta: Path, linhas: int, semente: int = 2026) -> Gabarito:
    """Um extrato e uma planilha com cerca de `linhas` linhas, para testar a fila (Marco 6)."""
    pasta.mkdir(parents=True, exist_ok=True)
    recebidos = linhas * 6 // 10
    mes = GeradorDeMes(BANCOS[2], semente).gerar(recebidos, linhas - recebidos)
    (pasta / "extrato_grande.csv").write_bytes(extrato_csv(mes.extrato))
    lancamentos_xlsx(mes.lancamentos, pasta / "lancamentos_grande.xlsx")
    return mes.gabarito


# O gerador só escreve dentro do repositório ou da pasta temporária do sistema.
RAIZ_DO_REPOSITORIO = Path(__file__).resolve().parents[3]
PASTAS_PERMITIDAS = (RAIZ_DO_REPOSITORIO, Path(tempfile.gettempdir()).resolve())


def pasta_segura(caminho: Path) -> Path:
    """Recusa caminhos fora das pastas permitidas (proteção contra path traversal)."""
    destino = caminho.resolve()
    if not any(destino.is_relative_to(base) for base in PASTAS_PERMITIDAS):
        raise ValueError(f"Pasta de saída fora do projeto: {destino}")
    return destino


def main() -> None:
    parser = argparse.ArgumentParser(description="Gera dados fictícios de conciliação.")
    parser.add_argument("--saida", type=Path, default=Path("../dados_exemplo"))
    parser.add_argument("--semente", type=int, default=2026)
    parser.add_argument(
        "--grande", type=int, metavar="LINHAS", help="gera só um par grande em <saida>/grande"
    )
    argumentos = parser.parse_args()
    pasta = pasta_segura(argumentos.saida)
    if argumentos.grande:
        print(f"grande: {gerar_grande(pasta / 'grande', argumentos.grande, argumentos.semente)}")
        return
    for banco, gabarito in gerar_tudo(pasta, argumentos.semente).items():
        print(f"{banco}: {gabarito}")


if __name__ == "__main__":
    main()
