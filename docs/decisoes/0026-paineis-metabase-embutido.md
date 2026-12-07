# ADR 0026. Painéis do Metabase dentro da tela

- **Status:** aceita
- **Data:** 07/12/2026

## Contexto
O RF12 pede painéis do Metabase dentro da tela. Cada empresa só pode ver os próprios números (RNF02), e o sistema inteiro deve subir com `docker compose up` (RNF07).

## Decisão
- **Embed assinado ("guest embed")**, disponível na versão gratuita. A API monta um link com um token de 30 minutos, assinado com um segredo que só ela e o Metabase conhecem. A empresa vai **dentro** do token, como parâmetro travado (`locked`).
- A tela mostra o link num `iframe`. Nenhum código do Metabase roda dentro da tela.
- **O Metabase só lê o esquema `paineis`** (visões), com o usuário `metabase_leitura`. Ele não alcança usuários, senhas nem auditoria.
- As visões usam a mesma regra do fechamento: a linha repetida em dois extratos da conta conta uma vez.
- **Configuração automática:** `metabase-banco` cria os usuários no PostgreSQL; `metabase-configurar` cria o administrador, a conexão e o painel pela API do Metabase. O número do painel vai para um arquivo que a API lê.
- As configurações do próprio Metabase ficam num banco `metabase` no mesmo PostgreSQL.
- Memória do Java limitada a 768 MB.

## Alternativas consideradas
- **Link público do Metabase:** quem tiver o endereço vê tudo, sem controle por empresa.
- **Embed com login de cada usuário no Metabase (SSO):** recurso pago.
- **Componente web `metabase-dashboard`:** exigiria carregar um script do Metabase dentro da tela.
- **Gráficos próprios no Blazor:** não atende o RF12 nem a ADR 0010.
- **Metabase com o banco interno H2:** não é recomendado pelo próprio Metabase.

## Consequências
- Os painéis mostram o aviso "Powered by Metabase" (condição da versão gratuita).
- Mais memória: o Metabase é o serviço mais pesado do conjunto, e a primeira subida leva vários minutos.
- Mudar um gráfico em `scripts/metabase/configurar.py` não altera um painel que já existe: é preciso apagar o painel no Metabase e subir de novo.
- Os administradores do Metabase veem os dados de todas as empresas. A porta 3000 só atende nesta máquina.
- Fora desta máquina, será preciso HTTPS e o endereço público do Metabase em `Metabase__UrlPublica`.
