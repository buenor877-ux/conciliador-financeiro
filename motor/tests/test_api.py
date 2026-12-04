from pathlib import Path

import pytest
from fastapi.testclient import TestClient

from motor import app as modulo_app
from motor.app import app
from motor.ficticio import gerar_tudo

cliente = TestClient(app)


@pytest.fixture(scope="module")
def pasta_dados(tmp_path_factory) -> Path:
    pasta = tmp_path_factory.mktemp("dados")
    gerar_tudo(pasta)
    return pasta


def enviar(pasta: Path, extrato: str, lancamentos: str, **parametros):
    return cliente.post(
        "/conciliar",
        params=parametros,
        files={
            "extrato": (extrato, (pasta / extrato).read_bytes()),
            "lancamentos": (lancamentos, (pasta / lancamentos).read_bytes()),
        },
    )


def test_conciliar_ofx(pasta_dados):
    resposta = enviar(pasta_dados, "extrato_banco_aurora.ofx", "lancamentos_banco_aurora.xlsx")

    assert resposta.status_code == 200
    corpo = resposta.json()
    assert corpo["resumo"]["taxa_automatica"] >= 0.80
    assert {"nivel", "extrato_id", "lancamento_id", "valor"} <= corpo["pares"][0].keys()
    assert {a["tipo"] for a in corpo["alertas"]} == {
        "duplicidade", "sem_lancamento", "sem_movimento", "valor_divergente",
    }  # fmt: skip
    # as linhas lidas voltam para a API C# gravar no banco
    assert len(corpo["movimentos"]) == corpo["resumo"]["movimentos_extrato"]
    assert len(corpo["lancamentos"]) == corpo["resumo"]["lancamentos"]
    assert corpo["movimentos"][0].keys() == {"id", "data", "valor", "descricao"}


def test_conciliar_csv_com_regras(pasta_dados):
    resposta = enviar(
        pasta_dados, "extrato_banco_litoral.csv", "lancamentos_banco_litoral.xlsx",
        dias_tolerancia=0,
    )  # fmt: skip
    assert resposta.status_code == 200
    assert resposta.json()["resumo"]["provaveis"] == 0


def test_arquivo_invalido_responde_422(pasta_dados):
    resposta = cliente.post(
        "/conciliar",
        files={"extrato": ("e.pdf", b"x"), "lancamentos": ("l.xlsx", b"x")},
    )
    assert resposta.status_code == 422
    assert ".ofx" in resposta.json()["detail"]


def test_regra_fora_do_limite_responde_422(pasta_dados):
    resposta = enviar(
        pasta_dados, "extrato_banco_aurora.ofx", "lancamentos_banco_aurora.xlsx",
        dias_tolerancia=99,
    )  # fmt: skip
    assert resposta.status_code == 422


def test_arquivo_grande_responde_413(monkeypatch):
    monkeypatch.setattr(modulo_app, "TAMANHO_MAXIMO", 10)
    resposta = cliente.post(
        "/conciliar",
        files={"extrato": ("e.ofx", b"x" * 11), "lancamentos": ("l.xlsx", b"x")},
    )
    assert resposta.status_code == 413
