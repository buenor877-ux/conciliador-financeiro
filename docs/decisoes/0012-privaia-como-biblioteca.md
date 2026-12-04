# ADR 0012. PrivaIA 2.0 como biblioteca

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O assistente com IA vai receber descrições de extratos, que trazem nomes, CPF, agência, conta e chaves PIX. O PrivaIA atual detecta CPF, CNPJ, e-mail, telefone e cartão.

## Decisão
- Evoluir o PrivaIA (Marco 9): agência e conta, chave PIX aleatória e nomes de pessoas.
- Transformar o PrivaIA em **biblioteca instalável**, usada pelo motor.

## Consequências
- O PrivaIA deixa de ser um projeto isolado e passa a ser reaproveitado.
- Mudanças no PrivaIA precisam manter os testes dos dois projetos passando.
