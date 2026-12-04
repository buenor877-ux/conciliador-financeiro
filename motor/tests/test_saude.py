from fastapi.testclient import TestClient

from motor import __version__
from motor.app import app

cliente = TestClient(app)


def test_saude_responde_ok():
    resposta = cliente.get("/saude")

    assert resposta.status_code == 200
    assert resposta.json() == {"status": "ok", "servico": "motor", "versao": __version__}
