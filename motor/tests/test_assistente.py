"""Marco 10: o assistente explica as divergências e nenhum dado pessoal sai."""

from datetime import date
from decimal import Decimal

import pytest
from fastapi.testclient import TestClient
from test_anonimizar import CPF, PASTA, pessoas_do_mes

from motor import assistente
from motor.app import app
from motor.assistente import AssistenteNaoConfigurado, Divergencia, FalhaNaIA, explicar
from motor.conciliacao import Regras, conciliar_arquivos
from motor.ficticio import BANCOS

cliente = TestClient(app)


class IAFalsa:
    """Guarda tudo o que "saiu" do sistema e responde repetindo a descrição."""

    def __init__(self) -> None:
        self.recebidos: list[str] = []

    def __call__(self, pedido: str) -> str:
        self.recebidos.append(pedido)
        return "Confira " + pedido.split('Descrição: "')[1].rstrip('"')


def divergencia(**mudancas) -> Divergencia:
    dados = {
        "tipo": "sem_movimento",
        "data": date(2026, 11, 5),
        "valor": Decimal("1500.00"),
        "descricao": "Recebimento cliente Ana Lima - NF 10 123.456.789-09",
    }
    return Divergencia(**(dados | mudancas))


def alertas_do_exemplo(banco):
    extrato = PASTA / f"extrato_{banco.arquivo}.{banco.formato}"
    planilha = PASTA / f"lancamentos_{banco.arquivo}.xlsx"
    resultado = conciliar_arquivos(
        extrato.name, extrato.read_bytes(), planilha.name, planilha.read_bytes(), Regras()
    )
    return resultado["alertas"]


@pytest.mark.parametrize("numero", range(len(BANCOS)), ids=[b.arquivo for b in BANCOS])
def test_nenhum_dado_pessoal_sai_ao_explicar_os_alertas_dos_exemplos(numero):
    alertas = alertas_do_exemplo(BANCOS[numero])
    ia = IAFalsa()

    for alerta in alertas:
        resultado = explicar(
            divergencia(
                tipo=alerta["tipo"],
                data=alerta["data"],
                valor=alerta["valor"],
                valor_lancamento=alerta.get("valor_lancamento"),
                descricao=alerta["descricao"],
            ),
            ia,
        )
        # A resposta volta com o texto real, para quem está na tela.
        assert alerta["descricao"] in resultado.explicacao
        assert not resultado.etiqueta_alterada

    assert len(ia.recebidos) == len(alertas) > 5
    saiu = " ".join(ia.recebidos).lower()
    assert not CPF.search(saiu)
    descricoes = " ".join(p.split('descrição: "')[1] for p in (r.lower() for r in ia.recebidos))
    palavras = {palavra.strip('".,') for palavra in descricoes.split()}
    assert not pessoas_do_mes(numero) & palavras


def test_pedido_leva_etiquetas_e_valores():
    ia = IAFalsa()

    resultado = explicar(
        divergencia(tipo="valor_divergente", valor=-1234.5, valor_lancamento=-1200), ia
    )

    assert "[NOME_1]" in resultado.enviado_para_ia
    assert "[CPF_1]" in resultado.enviado_para_ia
    assert "Ana Lima" not in resultado.enviado_para_ia
    assert "Valor: R$ 1.234,50 (saída)" in resultado.enviado_para_ia
    assert "Valor lançado no financeiro: R$ 1.200,00 (saída)" in resultado.enviado_para_ia
    assert "Ana Lima" in resultado.explicacao


def test_etiqueta_alterada_pela_ia_gera_aviso():
    resultado = explicar(divergencia(), lambda _: "Pergunte ao [nome_1].")

    assert resultado.etiqueta_alterada


class ClienteGeminiFalso:
    texto: str | None = "Explicação."
    chamadas: list[dict] = []

    def __init__(self, **opcoes) -> None:
        self.models = self

    def generate_content(self, **pedido):
        self.chamadas.append(pedido)
        if self.texto == "erro":
            raise ConnectionError("sem rede")
        return type("Resposta", (), {"text": self.texto})()


@pytest.fixture
def gemini(monkeypatch):
    monkeypatch.setattr(assistente.genai, "Client", ClienteGeminiFalso)
    monkeypatch.setenv("GEMINI_API_KEY", "chave-de-teste")
    monkeypatch.delenv("GEMINI_MODELO", raising=False)
    ClienteGeminiFalso.texto = "Explicação."
    ClienteGeminiFalso.chamadas = []
    return ClienteGeminiFalso


def test_chamada_ao_gemini(gemini):
    assert assistente.perguntar_ao_gemini("pedido") == "Explicação."
    assert gemini.chamadas[0]["model"] == assistente.MODELO_PADRAO
    assert gemini.chamadas[0]["contents"] == "pedido"


@pytest.mark.parametrize("texto", ["erro", None])
def test_falha_do_gemini(gemini, texto):
    gemini.texto = texto

    with pytest.raises(FalhaNaIA):
        assistente.perguntar_ao_gemini("pedido")


def test_sem_chave_nao_chama_o_gemini(monkeypatch):
    monkeypatch.delenv("GEMINI_API_KEY", raising=False)

    with pytest.raises(AssistenteNaoConfigurado):
        assistente.perguntar_ao_gemini("pedido")


CORPO = {
    "tipo": "sem_lancamento",
    "data": "2026-11-05",
    "valor": "-49.90",
    "descricao": "TARIFA PACOTE",
}


def test_rota_explicar(gemini):
    resposta = cliente.post("/explicar", json=CORPO)

    assert resposta.status_code == 200
    assert resposta.json()["explicacao"] == "Explicação."
    assert "TARIFA PACOTE" in resposta.json()["enviado_para_ia"]


def test_rota_sem_chave_responde_503(monkeypatch):
    monkeypatch.delenv("GEMINI_API_KEY", raising=False)

    resposta = cliente.post("/explicar", json=CORPO)

    assert resposta.status_code == 503
    assert "GEMINI_API_KEY" in resposta.json()["detail"]


def test_rota_com_falha_da_ia_responde_502(gemini):
    gemini.texto = "erro"

    resposta = cliente.post("/explicar", json=CORPO)

    assert resposta.status_code == 502
    assert "sem rede" not in resposta.text
