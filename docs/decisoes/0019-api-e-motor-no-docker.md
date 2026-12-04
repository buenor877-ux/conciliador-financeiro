# ADR 0019. API e motor rodando no Docker já no Marco 3

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
- O RNF07 pede que o sistema inteiro suba com `docker compose up`. Isso estava previsto para os marcos finais.
- Na máquina de desenvolvimento, o **Controle Inteligente de Aplicativos** do Windows bloqueia DLLs recém-compiladas. A API não roda com `dotnet run` (relatório 01).
- O "pronto quando" do Marco 3 exige usar a API pelo Scalar.

## Decisão
- `motor/Dockerfile` e `api/Dockerfile` criados agora. O `docker-compose.yml` sobe **PostgreSQL + motor + API**.
- A API dentro do Compose roda em modo `Development`: liga o Scalar e aplica as migrations ao iniciar.
- Os testes do C# continuam em container (`scripts/testar_api.ps1`). O container recebe acesso ao Docker para o Testcontainers criar o PostgreSQL de teste.
- O CI ganhou o job **Imagens Docker**, que constrói as duas imagens em todo PR.

## Alternativas consideradas
- **Desligar o Controle Inteligente de Aplicativos:** irreversível sem reinstalar o Windows. Descartado.
- **Deixar o Docker para o fim:** o Marco 3 não teria como ser testado à mão.

## Consequências
- Cada mudança no código pede `docker compose up -d --build` para ver o efeito.
- As imagens rodam **sem root** (usuário `motor` e `$APP_UID`), boa prática que o SonarCloud verifica.
- O modo `Development` no Compose é só para uso local. A publicação (Marco 11) terá configuração própria.
