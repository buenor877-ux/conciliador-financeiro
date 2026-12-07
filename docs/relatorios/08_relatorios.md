# Relatório 08. Relatórios

- **Data:** 07/12/2026
- **Branch:** `marco-8/relatorios`
- **Marco:** 8

## 1. O que foi feito
- **Fechamento do mês** por empresa, somando todas as contas: entradas, saídas, resultado, conciliadas, a confirmar, sem par, totais por conta e por categoria.
- **Excel (RF11):** 4 abas: Resumo, Extrato, Financeiro sem par, Alertas. Montado no motor (openpyxl).
- **PDF (RF11):** resumo e pendências. Desenhado na API (QuestPDF, licença Community, que você autorizou).
- **Painéis (RF12):** Metabase no Docker, com 3 gráficos: entradas e saídas por mês, saídas por categoria, situação das linhas.
- **Tela:** página **Fechamento do mês e painéis**, com link na página da empresa.
- **Configuração automática:** o Metabase fica pronto sozinho. Ninguém precisa clicar em nada.
- **5 rotas novas na API**, agora são 38.
- **Testes:** motor 79 (cobertura 99%), API 139, tela 67. Todos passaram.
- Documentos: ADRs 0026 e 0027; `03_arquitetura.md`, `05_formatos.md` e `README.md` atualizados.

## 2. O "Pronto quando" e a prova
> O fechamento do mês sai em Excel e em PDF, e os painéis aparecem na tela.

Feito com Docker Compose, numa empresa de teste nova ("Mercado Aurora (teste do fechamento)"), com os extratos do Banco Aurora e do Banco Horizonte:

| Conferência | Resultado |
|---|---|
| Fechamento de novembro de 2026 | 192 linhas, 142 conciliadas, 36 a confirmar, 14 sem par |
| Excel | saiu, 20 KB, em 2,3 segundos |
| PDF | saiu, 48 KB, em 8,7 segundos na 1ª vez e 3,4 na 2ª |
| Painel | os 3 gráficos responderam, com os mesmos números do fechamento |
| Trocar a empresa mexendo no endereço do painel | recusado |
| Usuário do Metabase tentando ler a tabela de usuários | recusado |

**Conferido na tela (07/12/2026):** você abriu a página no navegador e confirmou que os 3 gráficos apareceram e que o Excel e o PDF abriram. Eu não vi a página: o sistema de permissões não me deixou ler a senha de teste.

## 3. Problemas encontrados e corrigidos
- **O Excel de um mês com 250 mil linhas travou o computador.** O Docker parou de responder e precisei reiniciá-lo. Medi o motor: 50 mil linhas = 12 segundos e 160 MB; 250 mil = 80 segundos e 600 MB. Agora o Excel aceita até **100 mil linhas**; acima disso, avisa.
- **O Docker Desktop fechou sozinho** durante um teste do Metabase. Ele não registrou o motivo. A suspeita é falta de memória.
- **Descrição de extrato podia virar fórmula no Excel.** Uma descrição começando com `=` seria executada ao abrir. Agora todo texto é gravado como texto. Há teste.
- **Extratos que cobrem os mesmos dias contariam 2 vezes.** A mesma linha da mesma conta agora conta 1 vez.

- **O Sonar reprovou o 1º envio do pull request.** Ele leu `PASSWORD :'senha_leitura'` em `criar_banco.sh` como senha escrita no código. Era alarme falso: é o nome de uma variável. O comando passou a ser montado com `format`, e os 2 usuários do Metabase foram testados e continuam entrando.

## 4. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| openpyxl | Biblioteca Python de Excel | Montar a planilha | `motor/src/motor/fechamento.py` |
| QuestPDF | Biblioteca C# de PDF | Desenhar o PDF | `Servicos/FechamentoEmPdf.cs` |
| Metabase | Ferramenta de painéis | Os gráficos | `docker-compose.yml` |
| Embed assinado | Link com um token dentro | Mostrar o painel de **uma** empresa | `Servicos/LinkDoPainel.cs` |
| Visão (view) | Consulta salva no banco que parece tabela | O Metabase só enxerga isto | migration `Paineis` |
| `iframe` | Uma página dentro de outra | O painel dentro da tela | `Pages/Fechamento.razor` |
| `DISTINCT ON` | Comando do PostgreSQL | Contar a linha repetida 1 vez | `Dados/ConsultasDeFechamento.cs` |
| `DotNetStreamReference` | Envia bytes do servidor ao navegador | Baixar Excel e PDF | `Pages/Fechamento.razor` |

## 5. Decisões
- **A API calcula; Excel, PDF e tela só mostram (ADR 0027).** Assim os números são sempre iguais.
- **A empresa vai dentro do token do painel, travada (ADR 0026).** Quem está no navegador não consegue trocar.
- **O Metabase tem um usuário próprio no banco, só de leitura.**

## 6. Limites conhecidos
- **O Metabase é pesado.** Ele usa cerca de **1,3 GB** dos 2,8 GB do Docker. Seu computador tem 6 GB: com tudo ligado, sobra pouca memória.
- **A 1ª subida do Metabase leva uns 6 minutos.** Até lá, a página diz que o painel não está disponível.
- **O painel mostra todos os meses.** Ele não segue o mês escolhido na página.
- **O PDF lista no máximo 500 linhas** por tabela.
- **O link do painel vale 30 minutos.** Depois, recarregue a página.
- **Mudar um gráfico no código não muda o painel que já existe.** É preciso apagar o painel no Metabase.
- **Linha sem identificador no arquivo:** em casos raros, a regra de não contar 2 vezes pode errar.
- **QuestPDF:** gratuito só até US$ 1 milhão de receita por ano. Acima disso, é preciso comprar.
- **A empresa "Comércio Horizonte (teste da tela)" tem 250 mil linhas** de testes antigos. Nela o Excel recusa. É o esperado.

## 7. Como conferir
### 7.1 Subir o sistema
O seu `.env` ganhou 5 linhas `METABASE_...` (senhas aleatórias). Não precisa mexer.

```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
```
```powershell
docker compose up -d --build
```

Para economizar memória quando não for usar os painéis:
```powershell
docker compose stop metabase
```

### 7.2 Testes
```powershell
.\scripts\testar_api.ps1
```
Deve mostrar 2 linhas `Passed!`: uma com **139** (API) e outra com **67** (tela).

```powershell
.\scripts\testar_motor.ps1
```
Deve mostrar **79 passed**.

### 7.3 Ver o fechamento e o painel
1. Abra http://localhost:5200 e entre.
2. Abra **Mercado Aurora (teste do fechamento)**.
3. Clique em **Fechamento do mês e painéis**.
4. Veja os números do mês e, no fim da página, 3 gráficos.
5. Clique em **Baixar Excel** e em **Baixar PDF**. Abra os 2 arquivos.

## 8. Perguntas para estudo
1. Por que o painel recebe a empresa dentro de um token assinado, e não no endereço?
2. O que aconteceria se o Metabase usasse o mesmo usuário do banco que a API?
3. Por que uma célula começando com `=` é um risco?
4. Por que o Excel é montado no motor e o PDF na API?
5. O que o `DISTINCT ON` faz com 2 linhas iguais de extratos diferentes? Qual delas fica?
6. Por que um mês de 250 mil linhas gasta tanta memória?
