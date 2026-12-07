# ADR 0027. Fechamento do mês: Excel no motor, PDF na API

- **Status:** aceita
- **Data:** 07/12/2026

## Contexto
O RF11 pede o fechamento do mês em Excel e em PDF. O Marco 8 prevê openpyxl (Python) e QuestPDF (C#).

## Decisão
- **A API calcula** o fechamento (empresa + mês, todas as contas), com SQL no Dapper e contas em `decimal`. Excel, PDF e tela mostram os mesmos números.
- **O Excel é montado no motor** (`POST /fechamento/excel`, openpyxl). Os valores viajam como texto, para não passar por `float`.
- **Texto nunca vira fórmula** na planilha: as descrições vêm de arquivos de fora.
- **Excel até 100 mil linhas no mês** (422 acima disso). Medido no motor: 50 mil linhas = 12 s e 160 MB; 250 mil = 80 s e 600 MB, o suficiente para travar um computador de 6 GB.
- **O PDF é desenhado na API** com o QuestPDF. Cada lista para em 500 linhas; o Excel tem todas.
- Entram só importações concluídas. A mesma linha em dois extratos da conta (data, valor, identificador e descrição iguais) conta uma vez.
- **Licença do QuestPDF: Community**, declarada em `Program.cs` com a autorização do dono do projeto. É gratuita para pessoas, projetos de código aberto e organizações com receita anual de até US$ 1 milhão ([termos](https://questpdf.com/license/community.html), consultados em 07/12/2026).

## Alternativas consideradas
- **Excel na API (ClosedXML):** o Marco prevê openpyxl, e o motor já cuida de planilhas.
- **PDF convertido do Excel:** exigiria um LibreOffice no Docker.
- **iText:** licença AGPL ou paga.

## Consequências
- Sem o motor, o Excel responde 503; o PDF continua saindo.
- **Se o produto for vendido a uma organização acima do limite da licença, é preciso comprar o QuestPDF.** O mesmo vale para órgãos públicos e empresas de capital aberto.
- O formato `.xlsx` guarda números como ponto flutuante. As somas já vêm prontas da API.
- Linhas sem identificador no arquivo ganham um número pela posição; em casos raros, duas linhas iguais de arquivos diferentes podem ser contadas como uma, ou a mesma linha como duas.
