from datetime import datetime
from io import BytesIO

from fastapi.testclient import TestClient
from openpyxl import load_workbook

from motor.app import app

cliente = TestClient(app)

TIPO_EXCEL = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"


def pedido(descricao: str = "TARIFA PACOTE") -> dict:
    """Como a API manda: números em texto."""
    return {
        "empresa": "Comércio Teste",
        "cnpj": "11.222.333/0001-81",
        "mes": "2026-11",
        "gerado_em": "07/12/2026 10:00",
        "resumo": {
            "linhas": "2",
            "entradas": "1000.10",
            "saidas": "-49.90",
            "resultado": "950.20",
            "conciliadas": "1",
            "a_confirmar": "0",
            "sem_par_extrato": "1",
            "sem_par_lancamentos": "1",
            "alertas": "1",
        },
        "contas": [
            {
                "conta": "Principal",
                "linhas": "2",
                "entradas": "1000.10",
                "saidas": "-49.90",
                "sem_par": "1",
            }
        ],
        "categorias": [
            {
                "categoria": "Tarifas bancárias",
                "linhas": "1",
                "entradas": "0",
                "saidas": "-49.90",
                "sugeridas": "0",
            }
        ],
        "movimentos": [
            {
                "data": "2026-11-05",
                "conta": "Principal",
                "descricao": descricao,
                "valor": "-49.90",
                "situacao": "Sem par",
                "categoria": "Tarifas bancárias",
                "origem": "regra",
                "lancamento": None,
            }
        ],
        "lancamentos_sem_par": [
            {"data": "2026-11-09", "conta": "Principal", "descricao": "Venda", "valor": "10.00"}
        ],
        "alertas": [
            {
                "tipo": "Duplicidade",
                "data": "2026-11-05",
                "conta": "Principal",
                "descricao": descricao,
                "valor": "-49.90",
                "mensagem": "Parece repetido.",
            }
        ],
    }


def abrir(corpo: dict):
    resposta = cliente.post("/fechamento/excel", json=corpo)
    assert resposta.status_code == 200, resposta.text
    assert resposta.headers["content-type"] == TIPO_EXCEL
    return load_workbook(BytesIO(resposta.content))


def test_planilha_tem_as_quatro_abas_com_os_dados() -> None:
    pasta = abrir(pedido())

    assert pasta.sheetnames == ["Resumo", "Extrato", "Financeiro sem par", "Alertas"]
    resumo = {linha[0]: linha[1] for linha in pasta["Resumo"].iter_rows(values_only=True) if linha}
    assert resumo["Empresa"] == "Comércio Teste"
    assert resumo["Resultado do mês"] == 950.20
    assert resumo["Linhas no extrato"] == 2
    assert pasta["Financeiro sem par"]["C2"].value == "Venda"
    assert pasta["Alertas"]["F2"].value == "Parece repetido."


def test_data_e_dinheiro_ficam_como_data_e_numero() -> None:
    extrato = abrir(pedido())["Extrato"]

    assert extrato["A2"].value == datetime(2026, 11, 5)
    assert extrato["A2"].number_format == "DD/MM/YYYY"
    assert extrato["D2"].data_type == "n"
    assert extrato["D2"].value == -49.90
    assert extrato.freeze_panes == "A2"
    assert extrato.auto_filter.ref == "A1:H2"


def test_descricao_que_parece_formula_continua_sendo_texto() -> None:
    maldosa = '=HYPERLINK("http://exemplo.invalid","clique")'
    celula = abrir(pedido(maldosa))["Extrato"]["C2"]

    assert celula.data_type == "s"
    assert celula.value == maldosa


def test_caracteres_de_controle_sao_removidos() -> None:
    extrato = abrir(pedido("PIX\x00 \x0bRECEBIDO"))["Extrato"]

    assert extrato["C2"].value == "PIX RECEBIDO"


def test_mes_sem_nada_gera_planilha_so_com_os_titulos() -> None:
    corpo = pedido() | {
        "contas": [],
        "categorias": [],
        "movimentos": [],
        "lancamentos_sem_par": [],
        "alertas": [],
    }

    assert abrir(corpo)["Extrato"].max_row == 1


def test_pedido_incompleto_e_recusado() -> None:
    corpo = pedido()
    del corpo["resumo"]

    assert cliente.post("/fechamento/excel", json=corpo).status_code == 422
