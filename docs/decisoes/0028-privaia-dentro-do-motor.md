# ADR 0028. Como o PrivaIA entra no motor

- **Status:** aceita
- **Data:** 07/12/2026

## Contexto
O ADR 0012 decidiu que o PrivaIA vira biblioteca usada pelo motor. Faltava decidir como o motor a instala e como achar nomes em extratos, escritos em maiúsculas e abreviados.

## Decisão
- O código fica no repositório do PrivaIA (pasta `privaia_nucleo`). O Conciliador guarda o pacote pronto (`.whl`, poucos KB) em `motor/vendor/`.
- Nomes são achados de duas formas: **regra dos prefixos** (`PIX REC`, `PAGTO`, `Salário`...) e **spaCy** com o modelo `pt_core_news_sm`.
- Se o spaCy ou o modelo faltarem, o motor dá erro. Ele não segue sem esconder os nomes.

## Alternativas consideradas
- **Instalar direto do GitHub:** o CI só funcionaria depois do push no PrivaIA, e o `uv sync --no-build` não constrói pacotes de repositório.
- **Copiar o código para o motor:** ficariam duas versões para manter.
- **Só spaCy:** erra em texto todo em maiúsculas.

## Consequências
- Mudou o PrivaIA, é preciso gerar o pacote de novo e rodar `uv lock --upgrade-package privaia`.
- A imagem do motor fica maior e usa mais memória quando o modelo é carregado.
- A regra prefere esconder demais a esconder de menos: nomes de empresas também são escondidos.
