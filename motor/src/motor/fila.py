"""Consumidor da fila de conciliações (RabbitMQ), usado nas importações grandes (ADR 0023).

A API publica um pedido; este processo concilia e publica o resultado. Só a API grava no banco.

Uso:  python -m motor.fila        (endereço do RabbitMQ na variável RABBITMQ_URL)

Formato das mensagens (JSON compactado com gzip; correlation_id = id da importação):
    pedido     {"extrato": {"nome", "conteudo"}, "lancamentos": {"nome", "conteudo"},
                "dias_tolerancia", "similaridade_minima"}      conteúdo em base64
    resultado  {"situacao": "ok", "resultado": {...}}  ou  {"situacao": "erro", "erro": "..."}
"""

import base64
import gzip
import json
import logging
import os
import time
from typing import Any

import pika
from pika.adapters.blocking_connection import BlockingChannel
from pika.exceptions import AMQPError

from motor.conciliacao import Regras, conciliar_arquivos

FILA_PEDIDOS = "conciliacao.pedidos"
FILA_RESULTADOS = "conciliacao.resultados"
FILA_MORTAS = "conciliacao.mortas"

# Depois de 3 entregas sem confirmação (ex.: o processo caiu no meio), vai para as "mortas".
# A API declara as filas com exatamente os mesmos argumentos.
ARGUMENTOS_DA_FILA = {
    "x-queue-type": "quorum",
    "x-delivery-limit": 3,
    "x-dead-letter-exchange": "",
    "x-dead-letter-routing-key": FILA_MORTAS,
}

SEGUNDOS_PARA_RECONECTAR = 5

log = logging.getLogger("motor.fila")


def processar(corpo: bytes) -> bytes:
    """Concilia um pedido da fila e monta a mensagem de resultado. Nunca levanta exceção."""
    try:
        resultado = {"situacao": "ok", "resultado": _conciliar(corpo)}
    except ValueError as erro:
        resultado = {"situacao": "erro", "erro": str(erro)}
    except Exception:
        log.exception("Falha inesperada ao conciliar um pedido da fila.")
        resultado = {"situacao": "erro", "erro": "Falha inesperada no motor de conciliação."}
    return gzip.compress(json.dumps(resultado).encode("utf-8"))


def _conciliar(corpo: bytes) -> dict[str, Any]:
    pedido = json.loads(gzip.decompress(corpo))
    extrato, lancamentos = pedido["extrato"], pedido["lancamentos"]
    regras = Regras(
        dias_tolerancia=pedido["dias_tolerancia"],
        similaridade_minima=float(pedido["similaridade_minima"]),
    )
    return conciliar_arquivos(
        extrato["nome"],
        base64.b64decode(extrato["conteudo"]),
        lancamentos["nome"],
        base64.b64decode(lancamentos["conteudo"]),
        regras,
    )


def declarar_filas(canal: BlockingChannel) -> None:
    canal.queue_declare(FILA_MORTAS, durable=True, arguments={"x-queue-type": "quorum"})
    for fila in (FILA_PEDIDOS, FILA_RESULTADOS):
        canal.queue_declare(fila, durable=True, arguments=ARGUMENTOS_DA_FILA)


def ao_receber(canal: BlockingChannel, metodo: Any, propriedades: Any, corpo: bytes) -> None:
    """Concilia, publica o resultado e só então confirma o pedido."""
    log.info("Pedido recebido: importação %s", propriedades.correlation_id)
    resposta = processar(corpo)
    canal.basic_publish(
        exchange="",
        routing_key=FILA_RESULTADOS,
        body=resposta,
        properties=pika.BasicProperties(
            correlation_id=propriedades.correlation_id,
            content_type="application/json",
            content_encoding="gzip",
            delivery_mode=pika.DeliveryMode.Persistent,
        ),
        mandatory=True,
    )
    canal.basic_ack(metodo.delivery_tag)
    log.info("Resultado publicado: importação %s", propriedades.correlation_id)


def consumir(url: str) -> None:
    """Conecta e fica consumindo. Um pedido por vez."""
    parametros = pika.URLParameters(url)
    # A conciliação ocupa a mesma thread da conexão: o "sinal de vida" precisa ser folgado.
    parametros.heartbeat = 600
    conexao = pika.BlockingConnection(parametros)
    try:
        canal = conexao.channel()
        canal.confirm_delivery()  # basic_publish só volta quando o RabbitMQ guardou a mensagem
        canal.basic_qos(prefetch_count=1)
        declarar_filas(canal)
        canal.basic_consume(FILA_PEDIDOS, ao_receber)
        log.info("Esperando pedidos na fila %s.", FILA_PEDIDOS)
        canal.start_consuming()
    finally:
        if conexao.is_open:
            conexao.close()


def main() -> None:
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
    logging.getLogger("pika").setLevel(logging.WARNING)
    url = os.environ["RABBITMQ_URL"]
    while True:
        try:
            consumir(url)
            return  # só chega aqui se o consumo for encerrado de propósito
        except (AMQPError, OSError) as erro:
            log.warning(
                "Sem conexão com o RabbitMQ (%s). Tentando de novo em %s s.",
                type(erro).__name__,
                SEGUNDOS_PARA_RECONECTAR,
            )
            time.sleep(SEGUNDOS_PARA_RECONECTAR)


if __name__ == "__main__":
    main()
