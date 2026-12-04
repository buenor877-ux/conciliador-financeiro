from datetime import date
from pathlib import Path

import pytest
import xlsxwriter

from motor.leitores import (
    ArquivoInvalidoError,
    ler_extrato,
    ler_extrato_csv,
    ler_lancamentos,
    ler_ofx,
)

OFX = b"""OFXHEADER:100
DATA:OFXSGML
ENCODING:USASCII
CHARSET:1252

<OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
<STMTTRN><TRNTYPE>CREDIT<DTPOSTED>20261105235900[-3:BRT]<TRNAMT>1500.00<FITID>A1
<MEMO>PIX REC JO\xc3O</STMTTRN>
<STMTTRN><TRNTYPE>DEBIT<DTPOSTED>20261110<TRNAMT>-2000.00<NAME>TED ALUGUEL
<STMTTRN><TRNTYPE>DEBIT<DTPOSTED>20261111<TRNAMT>-49,90<FITID>A3<MEMO>TARIFA
</BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
"""


def test_ofx_usa_data_local_e_tolera_variacoes():
    tabela = ler_ofx(OFX)

    assert tabela.height == 3
    linhas = tabela.to_dicts()
    # 23:59 em Brasília continua sendo dia 05 (não vira dia 06 em UTC)
    assert linhas[0] == {"id": "A1", "data": date(2026, 11, 5), "valor": 150000,
                         "descricao": "PIX REC JOÃO"}  # fmt: skip
    # sem FITID ganha id gerado; sem MEMO usa NAME; tag sem fechamento é aceita
    assert linhas[1]["id"] == "E2"
    assert linhas[1]["descricao"] == "TED ALUGUEL"
    assert linhas[2]["valor"] == -4990


def test_ofx_sem_transacoes():
    with pytest.raises(ArquivoInvalidoError, match="Nenhuma transação"):
        ler_ofx(b"OFXHEADER:100\n<OFX></OFX>")


def test_ofx_transacao_sem_valor():
    with pytest.raises(ArquivoInvalidoError, match="TRNAMT"):
        ler_ofx(b"<OFX><STMTTRN><DTPOSTED>20261110<MEMO>X</STMTTRN></OFX>")


def test_extrato_csv_formato_brasileiro():
    conteudo = b"data;descricao;valor\n05/11/2026;Pix recebido de Ana;1.234,56\n"
    linha = ler_extrato_csv(conteudo).to_dicts()[0]
    assert linha == {"id": "E1", "data": date(2026, 11, 5), "valor": 123456,
                     "descricao": "Pix recebido de Ana"}  # fmt: skip


def test_extrato_csv_windows_1252_e_virgula():
    conteudo = "Data,Descrição,Valor\n05/11/2026,Tarifa serviço,-10.00\n".encode("cp1252")
    linha = ler_extrato_csv(conteudo).to_dicts()[0]
    assert linha["descricao"] == "Tarifa serviço"
    assert linha["valor"] == -1000


def test_lancamentos_xlsx(tmp_path: Path):
    caminho = tmp_path / "l.xlsx"
    with xlsxwriter.Workbook(caminho) as planilha:
        aba = planilha.add_worksheet()
        formato = planilha.add_format({"num_format": "dd/mm/yyyy"})
        for coluna, titulo in enumerate(["ID", "Data", "Descrição", "Valor"]):
            aba.write(0, coluna, titulo)
        aba.write(1, 0, "L1")
        aba.write_datetime(1, 1, date(2026, 11, 5), formato)
        aba.write(1, 2, "Aluguel")
        aba.write_number(1, 3, -3500.1)

    linha = ler_lancamentos(caminho.read_bytes(), "l.xlsx").to_dicts()[0]
    assert linha == {"id": "L1", "data": date(2026, 11, 5), "valor": -350010,
                     "descricao": "Aluguel"}  # fmt: skip


def test_lancamentos_csv():
    conteudo = b"data;descricao;valor\n01/11/2026;Internet;-199,90\n"
    assert ler_lancamentos(conteudo, "l.csv").to_dicts()[0]["valor"] == -19990


def test_colunas_obrigatorias():
    with pytest.raises(ArquivoInvalidoError, match="ausentes"):
        ler_lancamentos(b"data;historico\n01/11/2026;x\n", "l.csv")


@pytest.mark.parametrize("nome", ["l.pdf", "l.txt"])
def test_lancamentos_extensao_invalida(nome):
    with pytest.raises(ArquivoInvalidoError):
        ler_lancamentos(b"", nome)


def test_extrato_escolhe_leitor_pela_extensao():
    assert ler_extrato(OFX, "EXTRATO.OFX").height == 3
    assert ler_extrato(b"data;descricao;valor\n01/11/2026;x;1,00\n", "e.csv").height == 1
    with pytest.raises(ArquivoInvalidoError):
        ler_extrato(b"", "e.pdf")


def test_ids_repetidos_sao_recusados():
    conteudo = b"id;data;descricao;valor\nX1;01/11/2026;a;1,00\nX1;02/11/2026;b;2,00\n"
    with pytest.raises(ArquivoInvalidoError, match="repetidos"):
        ler_lancamentos(conteudo, "l.csv")
    ofx = b"<OFX><STMTTRN><DTPOSTED>20261110<TRNAMT>1<FITID>A</STMTTRN>" * 2 + b"</OFX>"
    with pytest.raises(ArquivoInvalidoError, match="repetidos"):
        ler_ofx(ofx)
