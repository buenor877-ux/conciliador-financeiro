# Relatório 11. Publicação

- **Data:** 07/12/2026
- **Branch:** `marco-11/publicacao`
- **Marco:** 11

## 1. O que foi feito
- **README final** com GIF e 4 imagens das telas.
- **Demonstração on-line** pronta em `demo/app.py`, testada. **Ainda não publicada.**
- **Roteiro do vídeo** e **rascunho do post** em `docs/publicacao/`.
- Testes do motor: 98 (3 são da demonstração).

As imagens foram tiradas de uma **cópia descartável** do sistema, com banco vazio e senhas de teste novas, apagada depois. Os seus dados não foram usados.

## 2. O que falta, e só você pode fazer
| O que | Por que eu não fiz |
|---|---|
| Publicar a demonstração no Streamlit | precisa entrar na sua conta |
| Gravar o vídeo | é a sua voz e a sua tela |
| Publicar o post no LinkedIn | publicar em seu nome é decisão sua |

### Publicar a demonstração (depois do merge no `main`)
1. No navegador, abra https://share.streamlit.io e entre.
2. Clique em **Create app** e escolha **Deploy a public app from GitHub**.
3. Repository: `buenor877-ux/conciliador-financeiro`. Branch: `main`. Main file path: `demo/app.py`.
4. Clique em **Deploy**.

**Pronto quando:** a página abre e mostra os números do Banco Aurora. Depois, o endereço entra no README.

## 3. Limites conhecidos
- Não há imagem dos **gráficos do Metabase**: faltou memória no computador na hora de fotografar.
- A imagem dos alertas mostra o botão **Explicar com IA**, mas o assistente ainda não foi testado com o Gemini de verdade.
- A demonstração mostra só o motor.

## 4. Perguntas para estudo
1. Por que a demonstração não deixa enviar arquivo?
2. Explique, com suas palavras, o caminho de um extrato desde o envio até o alerta aparecer na tela.
