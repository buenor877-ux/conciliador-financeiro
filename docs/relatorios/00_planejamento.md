# Relatório 00. Planejamento

- **Data:** 04/12/2026
- **Branch:** `docs/planejamento`
- **Marco:** 0 (antes de qualquer código)

## 1. O que foi feito
- `README.md`: apresentação do projeto e links para a documentação.
- `docs/01_visao.md`: o problema, para quem é, o objetivo e as metas.
- `docs/02_requisitos.md`: 17 requisitos funcionais, 9 não funcionais, regras de conciliação e o que fica de fora.
- `docs/03_arquitetura.md`: diagrama das peças, fluxo de uma importação e portas.
- `docs/04_marcos.md`: os 11 marcos com tarefas e critério de "pronto".
- `docs/decisoes/`: 14 ADRs, um por decisão.

## 2. Tecnologias desta etapa
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| Markdown | Formato de texto com marcações simples (`#` título, `|` tabela) | Escrever documentação que o GitHub mostra formatada | todos os `.md` |
| Mermaid | Linguagem para desenhar diagramas com texto | Diagramas de arquitetura que o GitHub desenha sozinho | `docs/03_arquitetura.md` |
| ADR | Modelo de documento de decisão | Registrar o porquê de cada escolha | `docs/decisoes/` |

## 3. Decisões
- Os documentos vêm **antes** do código: quem chega ao projeto entende o objetivo sem ler código.
- Os requisitos têm **código** (RF01, RNF01): commits e PRs podem citar o requisito que atendem.
- Cada requisito aponta o **marco** em que será entregue: rastreabilidade.
- **RNF01: dinheiro nunca em `float`.** O `float` guarda 0,1 + 0,2 como 0,30000000000000004. Em sistema financeiro isso vira diferença de centavos.
- **Só a API grava no banco** (arquitetura): um único dono dos dados evita inconsistência.

## 4. Como conferir
1. Abra a pasta `conciliador_Financeiro` no VS Code.
2. Abra `README.md` e aperte `Ctrl+Shift+V`: mostra a pré-visualização formatada.
3. Os diagramas Mermaid aparecem desenhados no GitHub depois do push. No VS Code, só com a extensão "Markdown Preview Mermaid Support".

## 5. Perguntas para estudo
1. Qual a diferença entre um requisito **funcional** e um **não funcional**? Dê um exemplo de cada deste projeto.
2. Por que a regra "cada movimento casa com no máximo um lançamento" é necessária para detectar pagamento em duplicidade?
3. Por que só a API grava no banco, e não o motor Python?
4. Se daqui a 6 meses trocássemos o Metabase pelo Power BI, o que faríamos com o ADR 0010?
5. Por que `empresa_id` em todas as tabelas desde o início, se o filtro por empresa só entra no Marco 4?
