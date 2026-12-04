# ADR 0001. Python para dados, C# para o sistema

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O projeto precisa de trabalho pesado com dados (ler e comparar extratos) e de um sistema de empresa (login, regras, histórico). O autor domina Python e quer aprender C#.

## Decisão
- **Python** faz o motor: leitura de arquivos, conciliação, aprendizado de máquina.
- **C#** faz o sistema: API, regras de negócio, segurança e tela.

## Alternativas consideradas
- Tudo em Python: mais rápido, mas não amplia o conhecimento.
- Java no lugar de C#: forte em bancos, mas C# combina com o ecossistema Microsoft (Excel) e tem muitas vagas corporativas no Brasil.

## Consequências
- Cada linguagem faz o que faz melhor.
- Dois serviços para manter e testar (dois jobs no CI).
