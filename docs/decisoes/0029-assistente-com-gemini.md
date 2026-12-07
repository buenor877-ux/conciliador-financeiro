# ADR 0029. Assistente com IA: Gemini, chamado só pelo motor

- **Status:** aceita
- **Data:** 07/12/2026

## Contexto
O RF17 pede um assistente que explique divergências sem expor dados pessoais. A descrição de um extrato traz nomes e CPF.

## Decisão
- A pergunta é feita **por alerta**, quando a pessoa clica. Nada é enviado sozinho.
- Só o **motor** fala com o Gemini, depois de passar a descrição pelo PrivaIA. Vão: o tipo do alerta, a data, os valores e a descrição mascarada. Não vão: empresa, CNPJ, conta nem usuário.
- A tela mostra **exatamente o que foi enviado**.
- Só Administrador ou Analista podem perguntar, e cada consulta fica na auditoria.
- Sem `GEMINI_API_KEY`, o sistema funciona normalmente e só o assistente avisa que está desligado.
- Modelo: o mesmo do PrivaIA (`gemini-3.5-flash-lite`), trocável por `GEMINI_MODELO`.

## Alternativas consideradas
- **A API C# chamar o Gemini:** o mascaramento está em Python; os dados teriam de dar uma volta.
- **Explicar todos os alertas na importação:** manda para fora muito mais do que o necessário e gasta a cota.
- **Modelo rodando no próprio computador:** a máquina tem 6 GB de memória.

## Consequências
- O que o PrivaIA não reconhecer (ex.: nome todo em minúsculas) vai junto. Por isso o projeto usa **só dados fictícios** (RNF04).
- A descrição vem de um arquivo e poderia tentar dar ordens à IA. O assistente só devolve texto, que a tela mostra sem executar nada.
- A resposta pode estar errada; a tela avisa para conferir.
