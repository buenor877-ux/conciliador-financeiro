# 02. Requisitos

**RF** = requisito funcional (o que o sistema faz).
**RNF** = requisito não funcional (como o sistema deve ser).
A coluna **Marco** diz em qual etapa de [04_marcos](04_marcos.md) o requisito é entregue.

## Requisitos funcionais

| Código | Requisito | Marco |
|---|---|---|
| RF01 | Cadastrar empresas | 3 |
| RF02 | Cadastrar contas bancárias de cada empresa | 3 |
| RF03 | Importar extrato bancário em **OFX** | 2 |
| RF04 | Importar extrato bancário em **CSV** (layout documentado) | 2 |
| RF05 | Importar lançamentos do financeiro em **Excel ou CSV** | 2 |
| RF06 | Recusar a importação do mesmo arquivo duas vezes | 3 |
| RF07 | Conciliar automaticamente em 3 níveis (ver regras abaixo) | 2 |
| RF08 | Confirmar ou rejeitar um par **provável**; conciliar à mão um **pendente** | 5 |
| RF09 | Criar regras ("descrição contém TARIFA → categoria Tarifas bancárias") | 7 |
| RF10 | Sugerir a categoria aprendendo com as correções anteriores | 7 |
| RF11 | Gerar relatório do fechamento em **Excel** e em **PDF** | 8 |
| RF12 | Mostrar painéis do **Metabase** dentro da tela | 8 |
| RF13 | Login com perfis: **Administrador**, **Analista** e **Leitor** | 4 |
| RF14 | Registrar quem fez o quê e quando (auditoria) | 4 |
| RF15 | Processar importações grandes em segundo plano (fila) | 6 |
| RF16 | Rodar tarefas agendadas (ex.: relatório diário) | 6 |
| RF17 | Assistente com IA que explica divergências, **sem expor dados pessoais** | 10 |

## Regras de conciliação (RF07)

Cada movimento do extrato casa com **no máximo um** lançamento, e vice-versa.

| Nível | Condição | Ação |
|---|---|---|
| **Exato** | mesmo valor (ao centavo), mesmo sentido (entrada/saída) e mesma data | concilia sozinho |
| **Provável** | mesmo valor e sentido, data com até **3 dias** de diferença e descrições parecidas (nota do rapidfuzz acima do limite configurado) | sugere; a pessoa confirma |
| **Pendente** | não achou par | a pessoa resolve |

Casos que o sistema deve **destacar**:
- dois movimentos iguais no extrato e um só lançamento → **possível pagamento em duplicidade**;
- movimento no extrato sem lançamento (ex.: tarifa) → **lançamento faltando**;
- lançamento sem movimento no extrato → **pagamento ou recebimento não ocorreu**.

## Requisitos não funcionais

| Código | Requisito |
|---|---|
| RNF01 | **Dinheiro nunca em `float`**: `decimal` no C#, `Decimal` no Python/Polars. Float gera erro de centavos. |
| RNF02 | **Multiempresa**: toda tabela tem `empresa_id`; um usuário só vê as empresas dele. |
| RNF03 | Senhas guardadas com hash; token JWT com prazo de validade. |
| RNF04 | **LGPD**: só dados fictícios; para a IA vai só o mínimo necessário, mascarado pelo PrivaIA. |
| RNF05 | Conciliar 1.000 linhas em menos de 1 minuto. |
| RNF06 | Cobertura de testes de 80% ou mais; CI e SonarCloud aprovados em todo PR. |
| RNF07 | O sistema inteiro sobe com `docker compose up`. |
| RNF08 | Logs estruturados (Serilog) com o identificador de cada requisição. |
| RNF09 | API documentada de forma interativa (Scalar). |

## Fora do escopo da versão 1
- Conexão direta com bancos (Open Finance).
- Exportação para sistemas contábeis específicos.
- Cobrança de assinatura.
- Aplicativo de celular.
