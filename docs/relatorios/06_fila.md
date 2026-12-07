# Relatório 06. Processamento em fila

- **Data:** 06/12/2026
- **Branch:** `marco-6/fila`
- **Marco:** 6

## 1. O que foi feito
- **RabbitMQ** no Docker Compose (serviço `rabbitmq`). Painel em http://localhost:15672.
- **Arquivos grandes vão para a fila (RF15).** "Grande" = extrato + lançamentos com 256 KB ou mais. Os pequenos continuam como antes.
  1. a API grava a importação como **NaFila** e responde na hora (código 202);
  2. um processo novo, o `motor-fila`, concilia;
  3. a API recebe o resultado, grava e marca **Concluída** (ou **Falhou**, com o motivo).
- **Tela:**
  - o painel mostra "Processando em segundo plano…" e se atualiza sozinho a cada 3 segundos;
  - as listas mostram 100 linhas por vez, com o botão "Mostrar mais";
  - a lista de importações marca "processando" ou "falhou";
  - "Confirmar todos" faz **um** pedido, e não um por par.
- **Hangfire (RF16)**, com 2 tarefas:
  - **relatório diário**, às 06:00 de Brasília, na página da empresa;
  - **importações paradas**, de hora em hora: o que está na fila há mais de 2 horas vira Falhou.
- **2 rotas novas na API**, agora são 24: `confirmar-todas` e `relatorios-diarios`.
- **Gerador de arquivo grande:** `--grande 50000`.
- **Testes:** API 104, tela 52, motor 60 (cobertura do motor: 99%). Todos passaram.
- Documentos: ADRs 0023 e 0024; `03_arquitetura.md`, `04_marcos.md`, `05_formatos.md` e `README.md` atualizados.

## 2. O "Pronto quando" e a prova
> Um extrato de 50 mil linhas não trava a tela.

Feito de verdade, no navegador, com Docker Compose (`extrato_grande.csv`, 2,6 MB, e `lancamentos_grande.xlsx`, 1,6 MB):

| Passo | Resultado |
|---|---|
| Enviar os 2 arquivos | A tela foi direto para o painel com "Processando em segundo plano…" |
| Esperar, sem clicar em nada | Os números apareceram sozinhos |
| Placar | 37.671 conciliados, 12.324 a confirmar, 21 + 18 pendentes, 38 alertas |
| Lista "A confirmar" | Desenhou 100 de 12.324 |
| Trocar de aba | Entre 0,05 e 0,45 segundo |

Pela API, com o mesmo par de arquivos: o envio respondeu em **1,2 segundo** e o resultado ficou pronto em **39 segundos**.

## 3. Problemas encontrados e corrigidos
- **A gravação era lenta demais:** 112 segundos e 845 MB de memória. Troquei a gravação linha por linha pelo `COPY` do PostgreSQL: **39 segundos** e 214 MB.
- **O alerta de "valor divergente" comparava todos com todos.** Com muitas linhas sem par, a memória estourava. Agora compara só com os vizinhos (data e valor próximos). No pior caso (nada bate), leva 43 segundos.
- **A API não conseguia ler o próprio pedido da fila.** Um registro tinha 2 construtores, e o leitor de JSON não sabia qual usar. A falha era silenciosa. Removi um construtor; um teste cobre isso.
- **O RabbitMQ 4 não conta "devolver a mensagem" como tentativa.** Meu 1º teste das mensagens mortas nunca terminava. Só a queda do consumidor conta. O teste agora simula uma queda.
- **O Windows (Smart App Control) passou a bloquear uma DLL do Python.** Criei `scripts\testar_motor.ps1`, que roda os testes do motor num container.

## 4. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| RabbitMQ | Fila de mensagens | Guardar o pedido até alguém processar | `docker-compose.yml` |
| Fila "quorum" | Tipo de fila que grava em disco e conta tentativas | Não perder pedido e parar depois de 3 falhas | `Fila/Mensagens.cs` |
| Confirmação (ack) | O consumidor avisa "terminei" | Se ele cair no meio, a mensagem volta | `ConsumidorDaFila.cs`, `motor/fila.py` |
| `RabbitMQ.Client` e `pika` | Bibliotecas do RabbitMQ em C# e em Python | Publicar e consumir | API e motor |
| `BackgroundService` | Serviço que roda junto com a API | Ficar esperando os resultados | `ConsumidorDaFila.cs` |
| `COPY` (PostgreSQL) | Carga em massa | Gravar mais de 100 mil linhas rápido | `GravadorEmLote.cs` |
| Hangfire | Agendador de tarefas | Relatório diário e limpeza | `Agendamento/` |
| `PeriodicTimer` | Relógio que repete | A tela perguntar se já terminou | `Pages/Painel.razor` |
| gzip | Compactação | Mensagens pequenas (2,9 MiB no lugar de 25 MiB) | `Mensagens.cs`, `fila.py` |

## 5. Decisões
- **Só arquivos grandes vão para a fila (ADR 0023).** Um arquivo pequeno fica pronto em 1 segundo; não precisa esperar.
- **Os arquivos viajam dentro da mensagem (ADR 0023).** API e motor não precisam dividir um disco.
- **Só a API grava no banco.** A regra continua igual.
- **Mensagem repetida não grava 2 vezes.** A API só grava se a importação ainda está NaFila.
- **Hangfire sem painel (ADR 0024).** O painel precisaria de login próprio.

## 6. Limites conhecidos
- **A tela aceita até 8 MB por arquivo** (a API, 10 MB).
- **O painel carrega todas as linhas na memória do servidor** (21,6 MB para 50 mil linhas), mesmo mostrando 100. Com muitas pessoas ao mesmo tempo, será preciso paginar na API.
- **O RabbitMQ recusa mensagens acima de 16 MiB.** Com 50 mil linhas usamos 2,9 MiB.
- **Se o banco recusar um resultado**, a API tenta a cada 2 segundos, até a importação virar Falhou (mais de 2 horas).
- **O alerta de valor divergente olha no máximo 50 vizinhos.**
- **Muitos valores iguais** nos arquivos ainda geram muitas comparações e deixam a conciliação mais lenta.
- **O relatório diário não vai por e-mail.** Fica só na tela.

## 7. Como conferir
### 7.1 Subir o sistema
O seu `.env` ganhou 2 linhas: `RABBITMQ_USER` e `RABBITMQ_PASSWORD` (senha aleatória). Não precisa mexer.

```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
```
```powershell
docker compose up -d --build
```

### 7.2 Testes
```powershell
.\scripts\testar_api.ps1
```
Deve mostrar 2 linhas `Passed!`: uma com **104** (API) e outra com **52** (tela).

```powershell
.\scripts\testar_motor.ps1
```
Deve mostrar **60 passed**.

### 7.3 Ver a fila funcionando
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro\motor
```
```powershell
python -m uv run python -m motor.ficticio --saida ../dados_exemplo --grande 50000
```
1. Abra http://localhost:5200 e entre.
2. Abra uma empresa. Cadastre uma **conta nova** (a mesma conta recusa o mesmo extrato 2 vezes).
3. Envie `dados_exemplo/grande/extrato_grande.csv` e `dados_exemplo/grande/lancamentos_grande.xlsx`.
4. Veja o aviso "Processando em segundo plano…". Em menos de 1 minuto os números aparecem.

### 7.4 Ver as tarefas agendadas
```powershell
docker exec -it conciliador-postgres psql -U conciliador -d conciliador -c "select key, value from hangfire.hash where field = 'Cron';"
```
Deve mostrar `relatorio-diario` e `importacoes-paradas`. O 1º relatório aparece na página da empresa depois das 06:00.

## 8. Perguntas para estudo
1. Qual a diferença entre responder 201 e 202?
2. Por que o consumidor só confirma a mensagem **depois** de terminar o trabalho?
3. A mesma mensagem pode chegar 2 vezes. O que impede de gravar tudo 2 vezes?
4. Para que serve a fila `conciliacao.mortas`?
5. Por que o `COPY` é mais rápido do que um `INSERT` por linha?
6. A tela pergunta a cada 3 segundos. Que outra forma existe de avisar a tela, e o que ela custaria?
7. Se o RabbitMQ estiver desligado, o que acontece com um envio grande? E com um pequeno?
