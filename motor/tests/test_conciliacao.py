from datetime import date

import polars as pl

from motor.conciliacao import Regras, conciliar
from motor.leitores import ESQUEMA


def tabela(*linhas):
    return pl.DataFrame(list(linhas), schema=ESQUEMA, orient="row")


def dia(numero):
    return date(2026, 12, numero)


def test_par_exato():
    r = conciliar(tabela(("e1", dia(10), -200000, "TED ALUGUEL")),
                  tabela(("l1", dia(10), -200000, "Aluguel")))  # fmt: skip
    assert [(p["nivel"], p["extrato_id"], p["lancamento_id"]) for p in r.pares] == [
        ("exato", "e1", "l1")
    ]
    assert r.alertas == []
    assert r.resumo()["taxa_automatica"] == 1.0


def test_par_provavel_com_data_diferente_e_descricao_parecida():
    r = conciliar(
        tabela(("e1", dia(6), 150000, "PIX REC MARIA S")),
        tabela(("l1", dia(5), 150000, "Recebimento cliente Maria Silva - NF 120")),
    )
    assert r.pares[0]["nivel"] == "provavel"
    assert r.pares[0]["similaridade"] >= 60


def test_fora_da_tolerancia_de_dias_fica_pendente():
    r = conciliar(tabela(("e1", dia(10), 150000, "PIX REC MARIA S")),
                  tabela(("l1", dia(5), 150000, "Recebimento Maria Silva")))  # fmt: skip
    assert r.pares == []
    assert {a["tipo"] for a in r.alertas} == {"sem_lancamento", "sem_movimento"}


def test_descricao_diferente_nao_vira_provavel():
    r = conciliar(tabela(("e1", dia(6), -50000, "PIX ENV JOAO")),
                  tabela(("l1", dia(5), -50000, "Pagamento fornecedor Gráfica Alfa")))  # fmt: skip
    assert r.pares == []


def test_mesmo_valor_e_data_escolhe_pela_descricao():
    r = conciliar(
        tabela(("e1", dia(5), -300000, "PIX ENV ANA COSTA"),
               ("e2", dia(5), -300000, "PIX ENV BRUNO LIMA")),
        tabela(("l1", dia(5), -300000, "Salário Bruno Lima"),
               ("l2", dia(5), -300000, "Salário Ana Costa")),
    )  # fmt: skip
    pares = {p["extrato_id"]: p["lancamento_id"] for p in r.pares}
    assert pares == {"e1": "l2", "e2": "l1"}


def test_um_para_um_e_duplicidade():
    r = conciliar(
        tabela(("e1", dia(12), -80000, "PIX FORNECEDOR XYZ"),
               ("e2", dia(13), -80000, "PIX FORNECEDOR XYZ")),
        tabela(("l1", dia(12), -80000, "Fornecedor XYZ")),
    )  # fmt: skip
    assert len(r.pares) == 1
    assert [(a["tipo"], a["extrato_id"]) for a in r.alertas] == [("duplicidade", "e2")]


def test_recebimento_repetido_nao_e_duplicidade():
    r = conciliar(
        tabela(("e1", dia(12), 80000, "PIX REC CLIENTE XYZ"),
               ("e2", dia(13), 80000, "PIX REC CLIENTE XYZ")),
        tabela(("l1", dia(12), 80000, "Cliente XYZ")),
    )  # fmt: skip
    assert [a["tipo"] for a in r.alertas] == ["sem_lancamento"]


def test_tarifa_sem_lancamento_e_lancamento_sem_movimento():
    r = conciliar(tabela(("e1", dia(15), -4990, "TARIFA PACOTE")),
                  tabela(("l1", dia(18), -99000, "Internet")))  # fmt: skip
    tipos = {(a["tipo"], a["extrato_id"], a["lancamento_id"]) for a in r.alertas}
    assert tipos == {("sem_lancamento", "e1", None), ("sem_movimento", None, "l1")}


def test_valor_divergente():
    r = conciliar(tabela(("e1", dia(20), -30500, "PIX ENV LUZ SA")),
                  tabela(("l1", dia(20), -30000, "Energia Luz SA")))  # fmt: skip
    assert len(r.alertas) == 1
    alerta = r.alertas[0]
    assert alerta["tipo"] == "valor_divergente"
    assert alerta["valor"] == "-305.00"
    assert alerta["valor_lancamento"] == "-300.00"
    assert "-5.00" in alerta["mensagem"]


def test_diferenca_grande_nao_e_divergencia():
    r = conciliar(tabela(("e1", dia(20), -60000, "PIX ENV LUZ SA")),
                  tabela(("l1", dia(20), -30000, "Energia Luz SA")))  # fmt: skip
    assert {a["tipo"] for a in r.alertas} == {"sem_lancamento", "sem_movimento"}


def test_regras_personalizadas():
    extrato = tabela(("e1", dia(10), 150000, "PIX REC MARIA S"))
    lancamentos = tabela(("l1", dia(5), 150000, "Recebimento Maria Silva"))
    r = conciliar(extrato, lancamentos, Regras(dias_tolerancia=5))
    assert r.pares[0]["nivel"] == "provavel"


def test_tabelas_vazias():
    r = conciliar(tabela(), tabela())
    assert r.resumo()["taxa_automatica"] == 0.0
    assert r.para_json()["pares"] == []


def test_divergencia_escolhe_o_valor_mais_proximo_entre_muitos():
    lancamentos = [
        (f"l{n}", dia(10), -100000 - n * 100, "Pagamento fornecedor Pires")
        for n in range(80, 0, -1)
    ]

    r = conciliar(tabela(("e1", dia(10), -100000, "PAGTO PIRES")), tabela(*lancamentos))

    alerta = next(a for a in r.alertas if a["tipo"] == "valor_divergente")
    assert alerta["lancamento_id"] == "l1"


def test_valor_parecido_mas_longe_na_data_nao_e_divergencia():
    r = conciliar(tabela(("e1", dia(20), -100600, "PAGTO PIRES")),
                  tabela(("l1", dia(10), -100000, "Pagamento fornecedor Pires")))  # fmt: skip

    assert {a["tipo"] for a in r.alertas} == {"sem_lancamento", "sem_movimento"}
