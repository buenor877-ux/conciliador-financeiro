# ADR 0024. Tarefas agendadas com Hangfire

- **Status:** aceita
- **Data:** 06/12/2026

## Contexto
O RF16 pede tarefas agendadas, como um relatório diário. Além disso, a fila (ADR 0023) precisa de uma rede de segurança para importações que ficaram presas.

## Decisão
- **Hangfire dentro da API**, guardando a agenda no próprio PostgreSQL (schema `hangfire`).
- **`relatorio-diario`:** todo dia às 09:00 UTC (06:00 em Brasília). Para cada empresa, grava os números do dia anterior na tabela `relatorios_diarios`. Rodar de novo no mesmo dia atualiza, não duplica.
- **`importacoes-paradas`:** de hora em hora. Importação `NaFila` há mais de 2 horas vira `Falhou`.
- **Desligado por padrão** (`Agendamento:Ligado`); o Docker Compose liga. Assim os testes não rodam tarefas sozinhos.
- **Sem o painel do Hangfire.** Ele precisaria de login próprio; sem isso, seria uma porta aberta.

## Alternativas consideradas
- **`BackgroundService` com um relógio:** sem dependência nova, mas não guarda o que já rodou nem tenta de novo quando falha.
- **Quartz.NET:** faz o mesmo, com mais configuração.
- **cron do sistema operacional:** ficaria fora do projeto e do Docker Compose.

## Consequências
- Se a API estiver desligada na hora marcada, a tarefa roda quando ela voltar.
- O relatório aparece só na tela (página da empresa) e na rota `relatorios-diarios`. Não há envio por e-mail.
- Entram 2 pacotes (`Hangfire.AspNetCore`, `Hangfire.PostgreSql`) e um aviso de uma dependência indireta foi desligado (`DAP005`).
