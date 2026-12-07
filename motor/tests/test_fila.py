import base64
import gzip
import json
from types import SimpleNamespace

import pytest
from pika.exceptions import AMQPConnectionError

from motor import fila

EXTRATO = b"data;descricao;valor\n10/12/2026;TED ALUGUEL;-2.000,00\n"
LANCAMENTOS = b"data;descricao;valor\n10/12/2026;Aluguel;-2.000,00\n"


def pedido(extrato: bytes = EXTRATO, nome: str = "extrato.csv") -> bytes:
    return gzip.compress(
        json.dumps(
            {
                "extrato": {"nome": nome, "conteudo": base64.b64encode(extrato).decode()},
                "lancamentos": {
                    "nome": "lancamentos.csv",
                    "conteudo": base64.b64encode(LANCAMENTOS).decode(),
                },
                "dias_tolerancia": 3,
                "similaridade_minima": 60,
            }
        ).encode()
    )


def ler(corpo: bytes) -> dict:
    return json.loads(gzip.decompress(corpo))


def test_pedido_vira_resultado_igual_ao_da_rota_http():
    resposta = ler(fila.processar(pedido()))

    assert resposta["situacao"] == "ok"
    assert resposta["resultado"]["resumo"]["exatos"] == 1
    assert resposta["resultado"]["movimentos"][0]["valor"] == "-2000.00"


def test_arquivo_invalido_vira_erro_com_a_mensagem():
    resposta = ler(fila.processar(pedido(b"qualquer coisa", "extrato.pdf")))

    assert resposta == {"situacao": "erro", "erro": "O extrato deve estar em .ofx ou .csv."}


def test_mensagem_estragada_vira_erro_generico():
    resposta = ler(fila.processar(b"isto nao e gzip"))

    assert resposta == {"situacao": "erro", "erro": "Falha inesperada no motor de conciliação."}


class CanalFalso:
    """Anota o que o consumidor faz, na ordem."""

    def __init__(self):
        self.passos = []
        self.filas = {}

    def queue_declare(self, nome, durable, arguments):
        self.filas[nome] = arguments

    def basic_publish(self, exchange, routing_key, body, properties, mandatory):
        self.passos.append(("publicar", routing_key, properties.correlation_id, ler(body)))

    def basic_ack(self, delivery_tag):
        self.passos.append(("confirmar", delivery_tag))

    def confirm_delivery(self):
        self.passos.append(("confirmacao_de_publicacao",))

    def basic_qos(self, prefetch_count):
        self.passos.append(("um_por_vez", prefetch_count))

    def basic_consume(self, nome, funcao):
        self.consumindo = nome

    def start_consuming(self):
        self.passos.append(("consumir", self.consumindo))


def test_publica_o_resultado_antes_de_confirmar_o_pedido():
    canal = CanalFalso()

    fila.ao_receber(
        canal, SimpleNamespace(delivery_tag=7), SimpleNamespace(correlation_id="abc"), pedido()
    )

    assert [p[0] for p in canal.passos] == ["publicar", "confirmar"]
    assert canal.passos[0][1:3] == (fila.FILA_RESULTADOS, "abc")
    assert canal.passos[1] == ("confirmar", 7)


class ConexaoFalsa:
    def __init__(self, canal):
        self.canal = canal
        self.is_open = True

    def channel(self):
        return self.canal

    def close(self):
        self.is_open = False


def test_consumir_declara_as_filas_com_limite_de_entregas(monkeypatch):
    canal = CanalFalso()
    conexao = ConexaoFalsa(canal)
    monkeypatch.setattr(fila.pika, "BlockingConnection", lambda parametros: conexao)

    fila.consumir("amqp://localhost/")

    assert canal.filas[fila.FILA_PEDIDOS]["x-delivery-limit"] == 3
    assert canal.filas[fila.FILA_PEDIDOS]["x-dead-letter-routing-key"] == fila.FILA_MORTAS
    assert ("um_por_vez", 1) in canal.passos
    assert ("consumir", fila.FILA_PEDIDOS) in canal.passos
    assert not conexao.is_open


def test_sem_rabbitmq_espera_e_tenta_de_novo(monkeypatch):
    tentativas = []
    esperas = []

    def consumir(url):
        tentativas.append(url)
        if len(tentativas) < 3:
            raise AMQPConnectionError

    monkeypatch.setenv("RABBITMQ_URL", "amqp://localhost/")
    monkeypatch.setattr(fila, "consumir", consumir)
    monkeypatch.setattr(fila.time, "sleep", esperas.append)

    fila.main()

    assert len(tentativas) == 3
    assert esperas == [5, 5]


def test_sem_o_endereco_nao_sobe(monkeypatch):
    monkeypatch.delenv("RABBITMQ_URL", raising=False)

    with pytest.raises(KeyError):
        fila.main()
