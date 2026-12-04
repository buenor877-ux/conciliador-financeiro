# ADR 0007. API com Controllers

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O ASP.NET Core oferece dois estilos de API: Controllers e Minimal APIs.

## Decisão
Usar **Controllers**.

## Alternativas consideradas
- Minimal APIs: mais enxuto, mas menos comum nos sistemas corporativos que o autor vai encontrar no trabalho.

## Consequências
- Organização clara em projetos grandes (um controller por assunto).
- Mais arquivos.
