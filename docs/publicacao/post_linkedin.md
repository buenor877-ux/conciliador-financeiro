# Rascunho do post no LinkedIn

Leia, mude o que não soar como você e só então publique. Publicar é com você.

---

Publiquei um projeto de portfólio: um **conciliador financeiro**.

Ele confere o extrato do banco contra os lançamentos do financeiro, concilia o que bate e aponta o que não bate: pagamento em duplicidade, tarifa não lançada, recebimento que não aconteceu.

O que tem nele:
• Motor de conciliação em Python (Polars, rapidfuzz, scikit-learn)
• API em C# com ASP.NET Core e PostgreSQL, tela em Blazor
• Fila com RabbitMQ para arquivos grandes
• Fechamento do mês em Excel e PDF e painéis no Metabase
• Assistente com IA que só recebe os dados depois de mascarados
• Testes, Docker e verificação de qualidade no SonarCloud

Usei IA (Claude Code) para escrever o código, trabalhando por etapas: eu conferia cada entrega, rodava e juntava ao projeto.

Os dados são todos fictícios.

Demonstração: https://conciliador-financeiro-bbn6epxbqumqfex9huhfaa.streamlit.app/
Código: https://github.com/buenor877-ux/conciliador-financeiro

---

**Sobre a frase da IA:** ela está aí porque é verdade, e uma pergunta em entrevista sobre o código vai aparecer. Se quiser mudar o texto, mantenha o que for verdade. Antes de publicar, vale conseguir explicar com suas palavras o que cada parte faz (os relatórios em `docs/relatorios/` têm perguntas de estudo para isso).
