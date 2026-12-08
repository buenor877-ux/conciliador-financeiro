# Relatório 10. Assistente com IA

- **Data:** 07/12/2026
- **Branch:** `marco-10/assistente`
- **Marco:** 10

## 1. O que foi feito
- Botão **Explicar com IA** em cada alerta aberto (aba **Alertas** do painel da conciliação).
- Rota nova na API: `POST /empresas/{empresaId}/importacoes/{id}/alertas/{alertaId}/explicacao`. São 39 rotas.
- Rota nova no motor: `POST /explicar`. É o único lugar que fala com o Gemini.
- A tela mostra a resposta e, em um item que abre, **o texto exato que saiu para a IA**.
- Cada consulta fica na auditoria.
- Testes: motor 95 (cobertura 99%), API 147, tela 70. Todos passaram.

## 2. O "Pronto quando" e a prova
> O assistente explica as divergências e os testes provam que nenhum dado pessoal saiu.

| Parte | Prova |
|---|---|
| Nenhum dado pessoal saiu | Um teste concilia os 3 exemplos, pede a explicação de **todos os alertas** a uma IA de mentira e confere que nenhum CPF ou nome chegou nela |
| Sem chave, não quebra | Testado no sistema ligado: responde "O assistente não está configurado" |
| O assistente explica | Testado em 08/12/2026 com o Gemini de verdade e dados fictícios: o nome saiu como `[NOME_1]` e voltou na resposta |

## 3. Limites conhecidos
- O que o PrivaIA não reconhecer vai junto. Use só dados fictícios.
- A IA pode errar. Confira antes de agir.
- A explicação não é guardada: recarregou a página, é preciso pedir de novo.
- A chave gratuita do Gemini tem limite de pedidos por minuto.

## 4. Como colocar a chave (feito em 08/12/2026)
Eu não digito chaves. Ela fica só no seu `.env`, que não vai para o GitHub.

1. Abra o arquivo `C:\Users\User\Documents\privaia\.env` e copie a linha que começa com `GEMINI_API_KEY=`.
2. Abra o arquivo `C:\Users\User\Documents\conciliador_Financeiro\.env` e cole a linha no fim. Salve.
3. No PowerShell, na pasta do conciliador:

```powershell
docker compose up -d motor
```

4. Na tela: abra uma importação, aba **Alertas**, clique em **Explicar com IA**.

**Pronto quando:** aparece um texto explicando o alerta.

## 5. Perguntas para estudo
1. Por que só o motor fala com o Gemini?
2. Por que mostrar à pessoa o texto que foi enviado?
3. O que acontece se a IA escrever `[nome_1]` em minúsculas?
