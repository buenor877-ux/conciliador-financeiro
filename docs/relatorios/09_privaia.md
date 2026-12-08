# Relatório 09. PrivaIA 2.0

- **Data:** 07/12/2026
- **Branches:** `marco-9/privaia` (Conciliador) e `marco-9/biblioteca` (PrivaIA)
- **Marco:** 9

## 1. O que foi feito
**No repositório do PrivaIA:**
- O detector virou uma biblioteca instalável: pasta `privaia_nucleo`, versão 2.0.0.
- Acha agora também: **agência**, **conta**, **chave PIX aleatória** e **nomes**.
- A API e a vitrine continuam funcionando como antes.
- 54 testes passando.

**No Conciliador:**
- O motor instala o PrivaIA e o spaCy (`motor/src/motor/anonimizar.py`).
- 83 testes no motor, cobertura 99%.

## 2. O "Pronto quando" e a prova
> Os extratos de exemplo saem sem nenhum dado pessoal visível, com testes.

O teste `motor/tests/test_anonimizar.py` lê os 3 extratos e as 3 planilhas de exemplo (189 linhas por banco), esconde os dados e confere:

| Conferência | Resultado |
|---|---|
| Sobrou algum CPF? | não |
| Sobrou alguma parte de nome sorteado pelo gerador? | não |
| Desfazendo as etiquetas, o texto volta igual? | sim |

## 3. Problemas encontrados e corrigidos
- Na 1ª rodada, 16 linhas ainda mostravam nomes. O spaCy tinha marcado a palavra `Salário` como nome, e isso atrapalhava a regra dos prefixos.
- Nomes começando com "da" ou "das" (`das Neves`) escapavam.

## 4. Tecnologias
| Tecnologia | O que é | Para que serve aqui |
|---|---|---|
| spaCy | Biblioteca Python que entende frases | Achar nomes no meio de um texto |
| `pt_core_news_sm` | Modelo de português do spaCy | O "conhecimento" que o spaCy usa |
| Expressão regular | Padrão de texto | CPF, conta, chave PIX, prefixos |
| Wheel (`.whl`) | Pacote Python pronto para instalar | Levar o PrivaIA para o motor |

## 5. Limites conhecidos
- **Nomes escritos só em minúsculas não são reconhecidos.**
- Um nome sem prefixo, em um texto todo em maiúsculas, pode escapar.
- Endereços não são detectados.
- Nomes de empresas também são escondidos (de propósito).
- O teste prova o resultado para os **extratos de exemplo**. Um banco com outro formato de descrição precisa de um prefixo novo.

## 6. Como conferir
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
```
```powershell
.\scripts\testar_motor.ps1
```
Deve mostrar **83 passed** (neste marco; o Marco 10 acrescenta mais).

## 7. Perguntas para estudo
1. Por que a regra dos prefixos funciona melhor que o spaCy nos extratos?
2. Por que é melhor o programa dar erro do que seguir sem o modelo?
3. O que significa uma biblioteca ser "instalável"?
