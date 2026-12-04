# 01. Visão do produto

## O problema
Toda empresa precisa conferir se o dinheiro que **passou pelo banco** é o mesmo que está **lançado no financeiro**.
Hoje isso é feito linha por linha no Excel.
Consequências:
- leva horas por mês;
- erros passam despercebidos: pagamento em duplicidade, tarifa não lançada, cliente que pagou e não foi baixado;
- o saldo do sistema deixa de ser confiável;
- o fechamento do mês atrasa.

## Para quem
| Usuário | O que precisa |
|---|---|
| Analista financeiro de empresa pequena ou média | conciliar as contas da própria empresa |
| Escritório de contabilidade | conciliar as contas de vários clientes (multiempresa) |
| Gestor | ver o resumo: quanto está conciliado e quanto está divergente |

## Objetivo da versão 1
Importar o extrato e os lançamentos, **conciliar sozinho a maior parte** e deixar para a pessoa só o que realmente precisa de atenção.

## O que o sistema NÃO é (versão 1)
- Não é um ERP: não emite nota, não controla estoque.
- Não se conecta direto ao banco (Open Finance).
- Não usa dados reais: só dados fictícios gerados por script.

## Como medimos o sucesso
| Indicador | Meta |
|---|---|
| Conciliação automática nos dados de exemplo | 80% ou mais |
| Tempo para conciliar 1.000 linhas | menos de 1 minuto |
| Dado pessoal enviado à IA sem máscara | zero |
| Cobertura de testes | 80% ou mais |
| Portão de qualidade do SonarCloud | aprovado |
