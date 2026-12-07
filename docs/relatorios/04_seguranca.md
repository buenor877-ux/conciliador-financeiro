# Relatório 04. Segurança

- **Data:** 06/12/2026
- **Branch:** `marco-4/seguranca`
- **Marco:** 4

## 1. O que foi feito
- **Login com e-mail e senha** (ASP.NET Identity). A senha é guardada como hash, nunca como texto.
- **Token JWT** com validade de 60 minutos. Toda rota pede o token, menos `/saude`, `/auth/login` e a documentação.
- **3 perfis:** Administrador, Analista e Leitor.
- **Acesso por empresa (RNF02):** cada usuário só vê as empresas ligadas a ele. O Administrador vê todas.
- **Filtro central:** toda rota com `{empresaId}` passa por um filtro antes do controller. Quem é de fora recebe **404**.
- **Auditoria (RF14):** login, usuário criado, acesso dado ou tirado, empresa, conta e importação criadas ficam registrados.
- **O banco não deixa alterar nem apagar a auditoria.** Um gatilho recusa `UPDATE`, `DELETE` e `TRUNCATE`.
- **Bloqueio:** 5 senhas erradas bloqueiam a conta por 15 minutos.
- **7 rotas novas**, agora são 18:
  - `POST /auth/login` e `GET /auth/eu`;
  - 4 rotas de `/usuarios`;
  - `GET /auditoria`.
- **9 tabelas novas**, criadas pela migration `Seguranca`:
  - 7 do Identity: `usuarios`, `perfis`, `usuarios_perfis` e outras 4;
  - `acessos_empresas`;
  - `auditoria`.
- **79 testes em C#.** Eram 47, entraram 32 novos.
- Documentos:
  - ADRs 0020 e 0021;
  - `04_marcos.md`, `05_formatos.md` e `README.md` atualizados.

## 2. O "Pronto quando" e a prova
> Um usuário de uma empresa não consegue ver dados de outra (com teste provando).

| Teste | O que prova |
|---|---|
| `Usuario_de_uma_empresa_nao_ve_nem_grava_dados_de_outra` | Um Analista da empresa A tenta as 7 leituras e as 2 gravações da empresa B. Todas dão 404, nada é gravado e o motor nem é chamado. |
| `Todas_as_rotas_com_empresaId_estao_protegidas` | O teste **pergunta à própria API** quais rotas têm `{empresaId}` (achou 11) e tenta cada uma como intruso: 404 ou 403. Com os mesmos ids, o dono da empresa consegue ler. Uma rota nova entra no teste sozinha. |
| `Lista_so_mostra_as_empresas_do_usuario` | `GET /empresas` e `GET /auth/eu` só mostram a empresa do usuário. |
| `Tirar_o_acesso_corta_na_hora_mesmo_com_o_token_valido` | Com o mesmo token, a empresa some logo depois que o Administrador tira o acesso. |

## 3. Ataques testados
| Ataque | Resultado | Teste |
|---|---|---|
| Entrar sem token | 401 | `Sem_token_responde_401` (4 rotas) |
| Token vencido | 401 | `Token_vencido_e_recusado` |
| Token assinado com outra chave | 401 | `Token_assinado_com_outra_chave_e_recusado` |
| Trocar "Leitor" por "Administrador" dentro do token | 401 (a assinatura não bate) | `Trocar_o_perfil_dentro_do_token_invalida_a_assinatura` |
| Token sem assinatura (`alg: none`) | 401 | `Token_sem_assinatura_alg_none_e_recusado` |
| Adivinhar senha | Bloqueio na 5ª tentativa, mesmo acertando depois | `Cinco_senhas_erradas_bloqueiam_a_conta...` |
| Descobrir se um e-mail existe | Mesma mensagem e quase o mesmo tempo de resposta | `Senha_errada_e_email_inexistente_dao_a_mesma_resposta` |
| Leitor tentando gravar | 403 | `Leitor_so_consulta` |
| Analista criando empresa ou usuário | 403 | `Analista_trabalha_na_empresa_mas_nao_administra` |
| Apagar a auditoria direto no banco | Erro do PostgreSQL | `Banco_recusa_alterar_ou_apagar_a_auditoria` (3 comandos) |

**XXE** (ataque por arquivo XML) não se aplica hoje: o motor não usa leitor de XML. O OFX é lido por um leitor próprio (ADR 0015). Rever quando entrar a NF-e.

## 4. Resultado de ponta a ponta (Docker Compose)
Banco que já tinha os dados do Marco 3. A migration nova rodou sozinha ao subir a API.

| Verificação | Resultado |
|---|---|
| `GET /saude` | 200 |
| `GET /empresas` sem token | 401 |
| Login do Administrador do `.env` | 200, perfil Administrador |
| Login com senha errada | 401 |
| `GET /auth/eu` | 200; vê a 1 empresa que já existia |
| `GET /auditoria` | 200; mostra `login.falha` e `login.sucesso` |
| `DELETE FROM auditoria` no `psql` | `ERROR: A tabela auditoria só aceita inclusão (DELETE).` |

## 5. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| ASP.NET Identity | Biblioteca de usuários, senhas e perfis | Cadastro, hash da senha, bloqueio, perfis | `Seguranca/ConfiguracaoDeSeguranca.cs` |
| `IdentityDbContext` | DbContext que já traz as tabelas do Identity | Usuários e perfis no mesmo banco | `Dados/ConciliadorDbContext.cs` |
| JWT (JSON Web Token) | "Crachá" assinado com dados da pessoa e validade | Provar quem é a pessoa em cada requisição | `Seguranca/Jwt.cs` |
| HMAC-SHA256 (HS256) | Assinatura com uma chave secreta | Quem não tem a chave não consegue criar nem alterar um token | `Seguranca/Jwt.cs` |
| JwtBearer | Middleware que confere o token | Assinatura, emissor, público, validade e algoritmo | `Seguranca/ConfiguracaoDeSeguranca.cs` |
| Política de autorização | Regra com nome ("PodeEditar") | Só Administrador e Analista gravam | `Seguranca/ConfiguracaoDeSeguranca.cs` |
| Política padrão (*fallback*) | Regra para rotas sem regra | Toda rota exige login, salvo as marcadas `[AllowAnonymous]` | `Seguranca/ConfiguracaoDeSeguranca.cs` |
| `IAsyncAuthorizationFilter` | Filtro que roda antes de ler o pedido | Conferir o acesso à empresa em todas as rotas | `Seguranca/Multiempresa.cs` |
| `IOptions` + `ValidateOnStart` | Configuração tipada e conferida | A API não sobe com chave JWT curta | `Seguranca/Jwt.cs` |
| Gatilho (*trigger*) do PostgreSQL | Código do banco que roda antes de uma operação | Recusar alteração e exclusão na auditoria | migration `Seguranca` |
| `EndpointDataSource` | Lista de todas as rotas da API | O teste de arquitetura descobre as rotas sozinho | `MultiempresaTests.cs` |
| `RandomNumberGenerator` | Gerador de números aleatórios seguro | Chave JWT e senha de teste sorteadas a cada execução | `Apoio/FabricaDaApi.cs` |

## 6. Decisões
- **404 em vez de 403 para quem é de fora (ADR 0020).** O 403 diria "a empresa existe, mas não é sua". O 404 não diz nada.
- **Um filtro só, e não uma checagem em cada controller (ADR 0020).** Esquecer a checagem em um endpoint novo é o erro mais comum de vazamento entre clientes. O teste que percorre as rotas segura isso.
- **O acesso à empresa é lido do banco a cada requisição.** Custa 1 consulta rápida. Em troca, tirar o acesso vale na hora.
- **O perfil fica dentro do token.** Trocar o perfil de alguém só vale no próximo login (até 60 minutos). Ainda não existe rota para trocar o perfil.
- **HS256 e não RS256 (ADR 0020).** Só a própria API confere os tokens. Uma chave secreta basta.
- **Mensagem de login sempre igual.** O motivo real (e-mail inexistente, senha errada, conta bloqueada) vai só para a auditoria. Quando o e-mail não existe, a API confere a senha contra um hash falso, para gastar o mesmo tempo.
- **Auditoria escrita à mão, na mesma transação (ADR 0021).** Registra o "porquê" e também o login, que não muda tabela nenhuma.
- **Auditoria sem chave estrangeira.** O registro sobrevive se o usuário ou a empresa forem apagados.
- **Criar empresa é só do Administrador.** O Analista trabalha dentro das empresas que recebeu.
- **Primeiro Administrador pelo `.env`.** É criado só quando o banco não tem nenhum usuário. Depois do primeiro login, `ADMIN_SENHA` pode sair do `.env`.
- **Sem segredo no código dos testes.** A chave JWT e as senhas são sorteadas a cada execução. Assim o Sonar não aponta "senha no código".
- **Seu `.env` ganhou 4 linhas** (`JWT_CHAVE`, `ADMIN_EMAIL`, `ADMIN_SENHA` e `ADMIN_NOME`), com valores sorteados. O `.env` continua fora do Git.

## 7. Limites conhecidos (para os próximos marcos)
- **Sem limite de tentativas por IP.** O bloqueio é por conta. Um atacante pode testar 4 senhas em cada uma de muitas contas. Solução: `RateLimiter` do ASP.NET no `/auth/login`.
- **Sem refresh token e sem logout.** O token vale até vencer. Entra com a tela (Marco 5).
- **Usuário apagado:** o token dele vale até vencer. Mas ele não vê nenhuma empresa, porque os vínculos somem junto.
- **Sem troca de senha nem de perfil** por rota. Entra com a tela.
- **Aviso no log do container:** "DataProtection-Keys ... may not be persisted". Hoje nada usa essas chaves (não há cookie). Se entrar login por cookie, guardar as chaves num volume.
- **Nomes de algumas chaves estrangeiras** do Identity ficaram com `asp_net_users` no meio (ex.: `fk_usuarios_claims_asp_net_users_user_id`). É só o nome da regra; não muda nada no funcionamento.

## 8. Como conferir
### 8.1 Testes
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
.\scripts\testar_api.ps1
```
Deve mostrar `Passed! - Failed: 0, Passed: 79`.

### 8.2 Usar pelo Scalar
```powershell
docker compose up -d --build
```
1. Abra o arquivo `.env` e veja `ADMIN_EMAIL` e `ADMIN_SENHA`.
2. Abra http://localhost:5100/scalar.
3. **Autenticacao → POST /auth/login.** Corpo: `{"email": "<ADMIN_EMAIL>", "senha": "<ADMIN_SENHA>"}`. Copie o `token`.
4. Na parte de autenticação do Scalar (**Authentication**), escolha **Bearer** e cole o token.
5. **Usuarios → POST /usuarios.** Crie um Leitor: `{"nome": "Leo", "email": "leo@teste.local", "senha": "LeitorTeste2026", "perfil": "Leitor"}`. Copie o `id`.
6. Faça login como o Leitor e troque o token no Authorize.
7. `GET /empresas` volta **vazio**: ele ainda não tem acesso a nenhuma empresa.
8. Volte ao token do Administrador. Use `PUT /usuarios/{id do Leo}/empresas/{id da empresa}`.
9. Volte ao token do Leo: agora a empresa aparece. `POST` de conta responde **403**.
10. Com o token do Administrador, veja `GET /auditoria`.

### 8.3 Ver no banco
```powershell
docker exec -it conciliador-postgres psql -U conciliador -d conciliador -c "select quando, usuario_email, acao, detalhes from auditoria order by quando desc limit 10;"
```

## 9. Perguntas para estudo
1. Qual a diferença entre **autenticação** (quem é você?) e **autorização** (o que você pode fazer?)? Onde cada uma acontece nesta API?
2. O JWT não é criptografado: qualquer um lê o conteúdo. Então por que ninguém consegue trocar o perfil dentro dele?
3. Por que responder 404, e não 403, para quem tenta ver uma empresa que não é sua?
4. Por que guardar o acesso à empresa no banco, e não dentro do token? Qual o custo dessa escolha?
5. O que é o ataque `alg: none`? Por que a API lista os algoritmos aceitos?
6. Por que a mensagem de login errado é sempre a mesma? O que é "enumeração de usuários"?
7. Por que a auditoria não tem chave estrangeira para `usuarios`?
8. O gatilho protege a auditoria contra quem? E contra quem ele **não** protege?
9. Como o teste `Todas_as_rotas_com_empresaId_estao_protegidas` descobre as rotas sem uma lista escrita à mão?
