import pytest
from fastapi.testclient import TestClient

from motor.app import app
from motor.categorias import Exemplo, LinhaSemCategoria, preparar, sugerir

TARIFA = Exemplo("TARIFA PACOTE SERVICOS", False, "tarifas")


def _linhas(*descricoes: str, entrada: bool = False) -> list[LinhaSemCategoria]:
    return [LinhaSemCategoria(str(n), d, entrada) for n, d in enumerate(descricoes)]


def test_preparar_tira_acento_numero_e_pontuacao():
    assert preparar("Salário  João - NF 120/3") == "SALARIO JOAO NF"


def test_uma_unica_correcao_ja_ensina():
    sugestoes = sugerir([TARIFA], _linhas("Tarifa Pacote Serviços 11/2026"))

    assert [(s.id, s.categoria, s.confianca) for s in sugestoes] == [("0", "tarifas", 100.0)]


def test_nao_chuta_quando_a_descricao_nao_se_parece():
    linhas = _linhas("ALUGUEL SALA COMERCIAL", "PIX ENV LOPES S.A.", "ENERGIA ELETRICA")

    assert sugerir([TARIFA], linhas) == []


def test_o_nome_pesa_mais_que_o_comeco_repetido():
    exemplo = Exemplo("PIX ENV LOPES S.A.", False, "fornecedores")
    linhas = _linhas(
        "PIX ENV LOPES S.A.",
        "PIX ENV CARDOSO E FILHOS",
        "PIX ENV VIEIRA LTDA",
        "PIX ENV MOREIRA",
    )

    assert [s.id for s in sugerir([exemplo], linhas)] == ["0"]


def test_entrada_nao_aprende_com_saida():
    assert sugerir([TARIFA], _linhas("TARIFA PACOTE SERVICOS", entrada=True)) == []


def test_a_maioria_das_correcoes_parecidas_vence():
    exemplos = [
        Exemplo("ENERGIA ELETRICA", False, "contas fixas"),
        Exemplo("ENERGIA ELETRICA", False, "contas fixas"),
        Exemplo("ENERGIA ELETRICA", False, "outras"),
    ]

    assert sugerir(exemplos, _linhas("ENERGIA ELETRICA"))[0].categoria == "contas fixas"


def test_linhas_repetidas_recebem_a_mesma_sugestao():
    sugestoes = sugerir([TARIFA], _linhas("TARIFA PACOTE SERVICOS", "TARIFA PACOTE SERVICOS 2"))

    assert sorted(s.id for s in sugestoes) == ["0", "1"]


@pytest.mark.parametrize(
    ("exemplos", "linhas"),
    [
        ([], _linhas("TARIFA")),
        ([TARIFA], []),
        ([Exemplo("123", False, "x")], _linhas("TARIFA")),
        ([TARIFA], _linhas("000 111")),
    ],
)
def test_sem_texto_para_comparar_nao_ha_sugestao(exemplos, linhas):
    assert sugerir(exemplos, linhas) == []


def test_rota_categorizar():
    resposta = TestClient(app).post(
        "/categorizar",
        json={
            "exemplos": [{"descricao": "IOF", "entrada": False, "categoria": "c1"}],
            "linhas": [{"id": "m1", "descricao": "IOF", "entrada": False}],
        },
    )

    assert resposta.status_code == 200
    assert resposta.json() == {"sugestoes": [{"id": "m1", "categoria": "c1", "confianca": 100.0}]}


def test_rota_categorizar_recusa_pedido_incompleto():
    assert TestClient(app).post("/categorizar", json={"linhas": []}).status_code == 422
