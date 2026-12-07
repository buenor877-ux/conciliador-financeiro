# ADR 0023. Importações grandes pela fila (RabbitMQ)

- **Status:** aceita
- **Data:** 06/12/2026
- **Detalha:** ADR 0004 (HTTP primeiro, RabbitMQ depois)

## Contexto
Um extrato de 50 mil linhas leva cerca de 40 segundos para ser lido, conciliado e gravado. Pelo HTTP, a tela ficaria parada esse tempo todo, e qualquer limite de tempo no caminho derrubaria o envio.

## Decisão
- **Corte por tamanho:** extrato + lançamentos com **256 KB ou mais** vão para a fila (`Fila:TamanhoMinimoEmBytes`). A API responde **202** com a importação no estado `NaFila`. Abaixo disso, nada muda: HTTP e **201**.
- **Estados da importação:** `NaFila`, `Concluida`, `Falhou`. Uma importação que falhou não impede o reenvio do mesmo arquivo.
- **Quem faz o quê:** a API publica o pedido; o `motor-fila` (mesma imagem do motor, processo `python -m motor.fila`) concilia e publica o resultado; **só a API grava no banco**.
- **Mensagem:** JSON compactado com gzip, com os arquivos dentro (base64). O `correlation_id` é o id da importação.
- **3 filas "quorum":** `conciliacao.pedidos`, `conciliacao.resultados` e `conciliacao.mortas`. Depois de 3 entregas sem confirmação, a mensagem vai para as mortas e a importação vira `Falhou`.
- **Confirmar só depois de guardar:** quem publica espera o RabbitMQ confirmar; quem consome só confirma depois de publicar o resultado ou gravar no banco.
- **Mensagem repetida não faz mal:** a API só grava se a importação ainda estiver `NaFila`.
- **Gravação em massa:** as linhas vindas da fila entram com o `COPY` do PostgreSQL, numa única transação.
- **Busca de valor divergente limitada:** o motor compara cada movimento sem par só com os lançamentos de data e valor próximos (no máximo 50). Antes, comparava todos com todos.
- **Sem `Fila:Url`, a fila fica desligada** e tudo é processado na hora.

## Alternativas consideradas
- **Volume compartilhado:** a mensagem levaria só o caminho do arquivo. Mensagens menores, mas API e motor teriam de dividir um disco, e alguém teria de apagar os arquivos depois.
- **Tarefa em segundo plano dentro da API, sem fila:** mais simples, mas o trabalho se perde se a API reiniciar.
- **Mandar tudo para a fila:** um arquivo pequeno, que fica pronto em 1 segundo, passaria a mostrar "processando".
- **O motor gravar direto no banco:** quebraria a regra de um único dono dos dados.

## Consequências
- Medido com 50 mil linhas: o envio responde em cerca de 1 segundo e o resultado fica pronto em cerca de 40 segundos.
- O RabbitMQ recusa mensagens acima de **16 MiB** (padrão). Com 50 mil linhas, o pedido tem 2,4 MiB e o resultado 2,9 MiB. Se o limite de 10 MB por arquivo aumentar, é preciso medir de novo.
- No RabbitMQ 4, devolver a mensagem (`nack`) **não** conta para o limite de 3 entregas; só a queda do consumidor conta. Se o banco ficar recusando um resultado, a API tenta a cada 2 segundos até a tarefa do ADR 0024 marcar a importação como `Falhou` (mais de 2 horas).
- O `GravadorEmLote` escreve os nomes das colunas: coluna nova nessas tabelas precisa entrar nele (o `FilaTests` confere).
- Há mais um serviço para manter no ar (RabbitMQ) e mais um processo (`motor-fila`).
