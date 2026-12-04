# ADR 0015. Leitor de OFX próprio no lugar do ofxtools

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O ADR 0001 previa a biblioteca `ofxtools`. No estudo, ela leu o arquivo, mas **converte as datas para UTC**:
- `20261110` (sem horário) vira `2026-11-10 00:00 UTC`, que em Brasília é **09/11 às 21h**;
- uma transação às 23:59 de Brasília vira o dia seguinte em UTC.

Na conciliação, a data é critério de casamento. Um dia de diferença transforma um par exato em provável, ou em pendente.

## Decisão
Escrever um leitor próprio (`motor/leitores.py`, cerca de 40 linhas) que:
- usa os **8 primeiros dígitos** de `DTPOSTED` (a data local informada pelo banco);
- aceita tags sem fechamento e a codificação Windows-1252, comuns nos bancos brasileiros.

## Alternativas consideradas
- `ofxtools` + reconverter para o fuso de Brasília: falha nas datas sem horário.
- `ofxparse`: sem atualização há anos.

## Consequências
- Menos uma dependência.
- O leitor cobre o OFX versão 1 (SGML), o usado pelos bancos brasileiros. Se aparecer um OFX versão 2 (XML) com estrutura diferente, o leitor precisa de teste novo.
