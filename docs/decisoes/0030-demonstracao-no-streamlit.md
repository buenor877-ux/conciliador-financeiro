# ADR 0030. Demonstração on-line só do motor, no Streamlit

- **Status:** aceita
- **Data:** 07/12/2026

## Contexto
O Marco 11 pede uma demonstração on-line. O sistema completo tem banco, fila, 2 APIs, tela e painéis, e usa mais de 2 GB de memória.

## Decisão
Publicar só o **motor**, numa página Streamlit (`demo/app.py`) no Streamlit Community Cloud, que é gratuito e já é usado no PrivaIA. A página usa apenas os arquivos de `dados_exemplo/` e **não aceita envio de arquivo**.

## Alternativas consideradas
- **Sistema completo numa nuvem:** precisa de conta nova, provavelmente paga, e de cuidar de segurança em um endereço aberto.
- **Deixar enviar arquivos:** alguém poderia colocar dados reais.

## Consequências
- Quem visita vê a conciliação funcionando, mas não vê a tela em Blazor, o login nem os relatórios; para isso há o GIF e o vídeo.
