# ADR 0020. Perfis, acesso por empresa e token JWT assinado com HS256

- **Status:** aceita
- **Data:** 06/12/2026
- **Detalha:** ADR 0009 (Identity e JWT) e ADR 0014 (multiempresa)

## Contexto
O Marco 4 precisa responder duas perguntas em toda requisição:
1. **O que** esta pessoa pode fazer? (ler, gravar, administrar)
2. **Onde** ela pode fazer? (em quais empresas)

E o "Pronto quando" exige provar que uma empresa não vê os dados de outra.

## Decisão
- **3 perfis fixos** (RF13): Administrador (tudo, todas as empresas), Analista (lê e grava nas suas empresas), Leitor (só lê nas suas empresas). Cada usuário tem 1 perfil.
- **Vínculo usuário ↔ empresa** numa tabela própria, `acessos_empresas`. O Administrador não precisa de vínculo.
- **Um filtro global** (`FiltroDeEmpresa`) confere o vínculo em **toda rota que tem `{empresaId}`**, antes do controller rodar. Nenhum controller precisa lembrar de checar.
- **Sem acesso = 404, não 403.** Responder 403 confirmaria que a empresa existe.
- **O vínculo é lido do banco a cada requisição**, não fica dentro do token. Tirar o acesso vale na hora.
- **Toda rota exige login** (política padrão). As exceções são marcadas uma a uma: `/saude`, `/auth/login` e a documentação.
- **JWT com HS256** (uma chave secreta só), validade de 60 minutos, folga de relógio de 30 segundos. A chave vem do `.env` (`JWT_CHAVE`) e a API não sobe se ela tiver menos de 32 caracteres.
- **Bloqueio**: 5 senhas erradas bloqueiam a conta por 15 minutos. A mensagem de erro é sempre a mesma, para não revelar se o e-mail existe.

## Alternativas consideradas
- **Checar a empresa dentro de cada controller.** Funciona, mas basta esquecer em um endpoint novo para vazar dados. O filtro central mais um teste que percorre todas as rotas impede isso.
- **Lista de empresas dentro do token.** Evita uma consulta ao banco, mas tirar o acesso só valeria quando o token vencesse (até 60 minutos).
- **Filtro global do EF Core (`HasQueryFilter`).** Bom como segunda camada, mas esconde a regra dentro do banco de dados e complica o Administrador e os testes. Fica para depois, se o sistema crescer.
- **RS256 (par de chaves).** Melhor quando outro sistema precisa conferir o token sem poder criar tokens. Aqui só a própria API confere, então HS256 é suficiente e mais simples.
- **Refresh token.** Evitaria o novo login a cada hora. Fica para o Marco 5, quando existir a tela.

## Consequências
- Um endpoint novo com `{empresaId}` já nasce protegido. O teste `Todas_as_rotas_com_empresaId_estao_protegidas` o encontra sozinho.
- Toda rota de empresa faz uma consulta a mais no banco (pela chave primária: rápida).
- Rotas sem `{empresaId}` que devolvem dados de empresa (como `GET /empresas`) precisam filtrar por conta própria (`EmpresasVisiveis`).
- Se um usuário for apagado, o token dele ainda vale até vencer. Os vínculos somem junto (cascata), então ele não vê nenhuma empresa nesse meio-tempo.
