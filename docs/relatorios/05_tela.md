# Relatório 05. Tela

- **Data:** 06/12/2026
- **Branch:** `marco-5/tela`
- **Marco:** 5

## 1. O que foi feito
- **Tela em Blazor** em http://localhost:5200, dentro do Docker Compose (serviço `tela`).
- **Login** com e-mail e senha. O token da API fica só no servidor da tela, nunca no navegador.
- **Empresas:** lista das empresas da pessoa. O Administrador também cadastra empresa.
- **Página da empresa:**
  - nova conciliação: escolher a conta, enviar o extrato e os lançamentos, dias de tolerância e similaridade mínima;
  - lista das importações;
  - contas e cadastro de conta.
- **Painel da conciliação:**
  - placar: conciliados, a confirmar, sem par no extrato, sem par no financeiro, alertas abertos;
  - barra de progresso (% do extrato conciliado);
  - 4 abas: **A confirmar**, **Pendentes**, **Conciliados**, **Alertas**.
- **Revisão (RF08):**
  - **Confirmar** um par provável, ou **Confirmar todos**;
  - **Rejeitar** um provável: as duas linhas voltam para os pendentes;
  - **Conciliar à mão:** escolher um movimento e um lançamento. A tela mostra a diferença. Os lançamentos de valor mais próximo sobem para o topo da lista;
  - **Desfazer** qualquer par.
- **Trocar senha** (era um limite do relatório 04).
- **4 rotas novas na API**, agora são 22:
  - `POST .../conciliacoes/{id}/confirmar`;
  - `DELETE .../conciliacoes/{id}`;
  - `POST .../conciliacoes` (à mão);
  - `POST /auth/senha`.
- **4 ações novas na auditoria:** `conciliacao.confirmada`, `conciliacao.desfeita`, `conciliacao.manual`, `senha.trocada`.
- **138 testes em C#:**
  - API: 90. Eram 79, entraram 11 (8 de conciliação, 3 de contrato);
  - tela: 48 (bUnit para as páginas; mais o cliente da API com respostas falsas e a tela de pé com `WebApplicationFactory`).
- Documentos:
  - ADR 0022;
  - `03_arquitetura.md`, `04_marcos.md`, `05_formatos.md` e `README.md` atualizados.

## 2. O "Pronto quando" e a prova
> Dá para fazer uma conciliação completa só pela tela.

**Prova 1. Teste automático** `Conciliacao_completa_pelo_cliente_da_tela`. Usa o **mesmo código** que a tela usa para falar com a API:
1. login;
2. cria empresa e conta;
3. envia os 2 arquivos;
4. confirma o provável;
5. concilia à mão o que sobrou;
6. confere: tudo conciliado, nada pendente, alertas resolvidos;
7. desfaz e as linhas voltam.

**Prova 2. Feito de verdade, no navegador**, com Docker Compose e os arquivos `extrato_banco_horizonte.ofx` e `lancamentos_banco_horizonte.xlsx`, entrando como um Analista de teste:

| Passo | Resultado |
|---|---|
| Abrir a tela sem login | Foi levado ao login |
| Login | Viu só a empresa dele |
| Enviar os arquivos | 71 conciliados, 18 a confirmar, 7 + 4 pendentes, 10 alertas |
| Confirmar 1 par | 72 conciliados, 17 a confirmar |
| Rejeitar "PAGTO MORAES" | O par sumiu; pendentes foram para 8 e 5 |
| Confirmar todos | 16 confirmados; 88 conciliados, 0 a confirmar |
| Conciliar à mão "PAGTO PIRES" (-1.653,10) com "Pagamento fornecedor Pires" (-1.646,94) | A tela mostrou "diferença de -R$ 6,16"; 89 conciliados (92,7%), pendentes 7 e 4 |
| Aba Conciliados | O par aparece como "À mão", com "(financeiro: -R$ 1.646,94)" |

## 3. Problemas encontrados e corrigidos
- **Bug achado por teste: senha errada no login não mostrava mensagem.** A API responde 401. A tela tratava todo 401 como "sessão vencida" e só recarregava o login. Correção: na página de login, o 401 vira mensagem.
- **`blazor.web.js` dava 404 dentro do Docker.** Sem esse arquivo, nenhum botão funciona. Causa: o SDK do .NET 10 só inclui o arquivo quando vê `.razor` na hora do `restore`. O `Dockerfile` faz o `restore` **antes** de copiar o código (para usar o cache). Correção: `<RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>` no `.csproj`.
- **Faltava espaço** entre os valores e "diferença" na barra de conciliação manual ("R$ 1.646,94diferença"). O Razor apaga espaços antes de um bloco `@if`. Correção: separador " · " e o teste agora confere o texto inteiro.
- **Sonar reprovou o 1º push do PR #5:**
  - **Segurança C** pela regra S5693: a tela aceitava arquivos de 10 MB, e o Sonar pede no máximo 8 MB. A tela guarda o arquivo na memória do servidor antes de enviar, então baixei para **8 MB**. A API continua aceitando 10 MB;
  - 2 avisos S6964: `movimentoId` e `lancamentoId` viraram obrigatórios no JSON (`[JsonRequired]`). Sem eles, a API responde 400 em vez de usar um id vazio;
  - **cobertura 77,6%** (mínimo 80%). Entraram 12 testes na tela, cobrindo o `Program.cs` e as respostas de erro sem JSON. O `ReconnectModal.razor.js` (JavaScript copiado do modelo da Microsoft) saiu da conta de cobertura.
- **Healthcheck do Compose:** a imagem da API não tem `curl`, e o truque `/dev/tcp` não funciona no `sh`. A tela só espera a API **iniciar**; se a API ainda não respondeu, a tela mostra "Não foi possível falar com a API".

## 4. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| Blazor Web App (Interactive Server) | Tela em C# que roda no servidor | Toda a tela, sem JavaScript próprio | `tela/Conciliador.Tela` |
| SignalR | Conexão aberta entre navegador e servidor | Leva cliques ao servidor e devolve as mudanças da tela | embutido no Blazor |
| `ProtectedSessionStorage` | Armazenamento da aba, cifrado | Lembrar o login enquanto a aba está aberta | `Acesso/SessaoDoUsuario.cs` |
| Data Protection | Cifra do ASP.NET | Ninguém lê nem altera a sessão guardada no navegador | `Program.cs` |
| `IHttpClientFactory` (cliente tipado) | Fábrica de `HttpClient` | Chamar a API sem esgotar conexões | `Program.cs` |
| `InputFile` | Componente de envio de arquivo | Extrato e lançamentos (até 8 MB cada) | `Pages/EmpresaPagina.razor` |
| `EditForm` + DataAnnotations | Formulário com validação | Login, conta, empresa, senha | `Pages/*.razor` |
| bUnit | Testes de componentes Blazor sem navegador | Clicar, preencher e conferir a tela em memória | `tela/Conciliador.Tela.Tests` |
| Teste de contrato | Teste que usa o cliente de um lado contra o servidor do outro | Garantir que tela e API falam o mesmo JSON | `ContratoDaTelaTests.cs` |

## 5. Decisões
- **Blazor Server, e não WebAssembly (ADR 0022).** O token fica no servidor. Script nenhum no navegador consegue roubá-lo.
- **Sem pré-renderização (ADR 0022).** A sessão só pode ser lida depois que a conexão existe.
- **Sem refresh token (ADR 0022).** Depois de 60 minutos, a pessoa entra de novo e volta para a mesma página.
- **Modelos próprios na tela + teste de contrato (ADR 0022).** A tela não carrega o banco nem o Identity. Se a API mudar um campo, o teste quebra.
- **Conciliação à mão aceita valores diferentes.** Caso real: juros ou tarifa somados no banco. A tela mostra a diferença antes, e a auditoria guarda o valor da diferença.
- **Rejeitar = apagar o par.** As linhas voltam aos pendentes. A auditoria guarda que o par existiu e qual era o nível.
- **Alerta "resolvido".** Um alerta "sem lançamento" ou "sem movimento" fica resolvido quando a linha é conciliada à mão. Não é gravado: é calculado na leitura.
- **Duas pessoas conciliando a mesma linha ao mesmo tempo:** o índice único do banco segura e a API responde 409.
- **CSS próprio, sem biblioteca** (Bootstrap etc.). Menos peso e nada de fora.
- **Cabeçalhos de segurança na tela:** `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy: no-referrer`.

## 6. Limites conhecidos
- **Sem limite de tentativas por IP.** Continua do relatório 04. Agora, para a API, todo login vem do mesmo IP (o da tela). O limite por IP terá de ser feito na tela.
- **Trocar a senha não derruba tokens antigos.** Eles valem até vencer (no máximo 60 minutos).
- **Reiniciar a tela desloga todo mundo.** As chaves do Data Protection ficam só na memória do container.
- **A lista de importações mostra os números do motor**, de quando o arquivo foi enviado. Os números atualizados (depois de confirmar e conciliar à mão) aparecem no painel.
- **O caminho no topo do painel mostra "Empresa"**, e não o nome da empresa.
- **Sem tela para administrar usuários e acessos.** Continua pelo Scalar.

## 7. Como conferir
### 7.1 Testes
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro
```
```powershell
.\scripts\testar_api.ps1
```
Deve mostrar 2 linhas `Passed!`: uma com **90** (API) e outra com **48** (tela).

### 7.2 Usar a tela
```powershell
docker compose up -d --build
```
1. Abra http://localhost:5200. Entre com `ADMIN_EMAIL` e `ADMIN_SENHA` do `.env`.
2. Clique em **Nova empresa** e cadastre uma (CNPJ fictício válido).
3. Abra a empresa. Cadastre uma conta (banco com 3 dígitos, ex.: `341`).
4. Em **Nova conciliação**: escolha a conta e envie `dados_exemplo/extrato_banco_horizonte.ofx` e `dados_exemplo/lancamentos_banco_horizonte.xlsx`.
5. No painel:
   - aba **A confirmar**: confirme um par e rejeite outro;
   - aba **Pendentes**: escolha um movimento à esquerda e um lançamento à direita. Veja a diferença e clique em **Conciliar à mão**;
   - aba **Conciliados**: o par aparece como "À mão". Clique em **Desfazer** para ver as linhas voltarem.
6. Clique em **Trocar senha** no topo, se quiser testar.

### 7.3 Ver a auditoria no banco
```powershell
docker exec -it conciliador-postgres psql -U conciliador -d conciliador -c "select quando, usuario_email, acao, detalhes from auditoria where acao like 'conciliacao.%' order by quando desc limit 10;"
```

## 8. Perguntas para estudo
1. No Blazor Server, onde roda o código C# da tela? O que viaja pela conexão SignalR?
2. Por que guardar o token no servidor é mais seguro do que no `localStorage` do navegador?
3. Por que a pré-renderização atrapalha a leitura do `ProtectedSessionStorage`?
4. O que um teste de contrato pega que um teste de unidade não pega?
5. Por que o `?volta=` do login só aceita caminhos que começam com `/` (e não com `//`)? Que ataque isso evita?
6. Duas pessoas clicam em "Conciliar à mão" na mesma linha ao mesmo tempo. Quem segura: o código ou o banco? Por quê?
7. O 401 significa "não sei quem você é". Por que, na página de login, ele não pode ser tratado como "sessão vencida"?
