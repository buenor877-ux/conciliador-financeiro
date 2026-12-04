# ADR 0003. FastAPI para expor o motor

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
A API em C# precisa pedir ao motor Python que concilie.

## Decisão
O motor vira um serviço web com **FastAPI**.

## Alternativas consideradas
- Flask: mais simples, menos recursos prontos (validação, documentação).
- Django: pesado demais para um serviço de cálculo.

## Consequências
- Documentação automática das rotas do motor.
- O autor já usou FastAPI no PrivaIA.
