# ADR 0025. Categorias: regras primeiro, depois aprender com as correções

- **Status:** aceita
- **Data:** 07/12/2026

## Contexto
O RF09 pede regras ("descrição contém TARIFA → Tarifas bancárias") e o RF10 pede sugestões que aprendam com as correções. O "Pronto quando" do Marco 7: depois de corrigir um tipo de lançamento, o sistema passa a sugerir sozinho.

## Decisão
- **A categoria é da linha do extrato.** É o dinheiro que de fato passou, e inclui o que não tem lançamento no financeiro (tarifas, IOF).
- **Tabela separada** (`categorizacoes`): o movimento é um fato do arquivo; a categoria é uma interpretação que pode mudar.
- **Ordem:** escolha manual > regra > sugestão. A manual nunca é sobrescrita. Entre duas regras, ganha a de texto mais comprido.
- **Aprendizado por vizinhos mais próximos** no motor (scikit-learn): as descrições viram vetores TF-IDF de pedaços de palavras, e a linha recebe a categoria das correções mais parecidas. Abaixo de 50% de semelhança, **não sugere nada**. Entrada só aprende com entrada, saída só com saída.
- **Nenhum modelo é guardado.** A cada pedido, a API manda as correções daquela empresa (até 10.000) e as linhas; o motor treina na hora.
- **Só a escolha manual ensina.** Regras e sugestões não viram exemplo.
- **Falha do motor não derruba a importação:** as regras são aplicadas e as sugestões ficam para depois.

## Alternativas consideradas
- **Classificador treinado (regressão logística, Naive Bayes):** precisa de pelo menos 2 categorias com vários exemplos, e sempre escolhe uma delas, mesmo para uma descrição que nunca viu.
- **Guardar o modelo treinado em arquivo:** exigiria saber quando treinar de novo, separar por empresa e carregar arquivos `pickle` (que executam código ao abrir).
- **Comparar texto igual, sem biblioteca:** não reconheceria `PAGTO ENERGIA ELETRICA` como parecido com `PIX ENV ENERGIA ELETRICA`.

## Consequências
- Uma única correção já ensina.
- O aprendizado de uma empresa não vaza para outra.
- Descrições que só têm em comum o tipo (`PIX ENV <nome>`) **não** são ligadas: o nome pesa mais que o começo repetido. Para isso existem as regras.
- Se há várias correções diferentes para o mesmo texto, vence a maioria, não a mais nova.
- A imagem do motor cresce (scikit-learn e SciPy).
- Num extrato grande, as categorias aparecem alguns segundos depois dos números (8,5 s com 50 mil linhas).
