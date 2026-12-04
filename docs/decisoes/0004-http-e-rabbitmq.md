# ADR 0004. HTTP primeiro, RabbitMQ depois

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
A API conversa com o motor. Arquivos pequenos são processados em segundos; arquivos grandes podem levar minutos.

## Decisão
- Marcos 2 a 5: **HTTP** (a API chama e espera a resposta).
- Marco 6: **RabbitMQ** para importações grandes (a API deixa um pedido na fila e responde na hora).

## Alternativas consideradas
- gRPC: mais rápido, mais difícil de testar na mão.
- pythonnet (Python dentro do C#): frágil e pouco usado.

## Consequências
- Começa simples e evolui para mensageria, como acontece em empresas.
- A fila exige tratar mensagens repetidas e falhas (reprocessamento).
