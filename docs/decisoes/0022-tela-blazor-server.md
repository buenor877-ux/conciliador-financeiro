# ADR 0022. Tela em Blazor Server, token só no servidor e testes de contrato

- **Status:** aceita
- **Data:** 06/12/2026
- **Detalha:** ADR 0008 (Tela em Blazor)

## Contexto
O ADR 0008 escolheu Blazor, mas não disse **qual** Blazor nem onde fica o token da API. Também dizia "reaproveitando classes da API". O Marco 5 precisava decidir isso.

## Decisão
- **Blazor Web App, modo Interactive Server, sem pré-renderização.** A tela roda no servidor e conversa com o navegador por uma conexão (SignalR). O navegador não baixa .NET.
- **O token JWT nunca vai para o navegador.** Fica num objeto do servidor (`SessaoDoUsuario`), um por conexão. Quem chama a API é o servidor da tela.
- **Sessão guardada no `ProtectedSessionStorage`.** O navegador guarda só um texto cifrado (Data Protection). Fechar a aba apaga. Se o texto não puder ser lido, a sessão é descartada e a pessoa volta ao login.
- **Sem refresh token.** Quando o token vence (60 minutos), a tela leva ao login e volta para a página onde a pessoa estava (`?volta=`, só caminhos internos).
- **Biblioteca `Conciliador.Tela.Cliente`.** Tem os modelos e o `ClienteDaApi`. A tela usa, e os testes da API também usam: os **testes de contrato** chamam a API de verdade com o cliente da tela.
- **A tela não reaproveita as classes da API.** Ela tem os próprios modelos. Isso substitui a consequência "reaproveitando classes da API" do ADR 0008.

## Alternativas consideradas
- **Blazor WebAssembly.** O token teria de ficar no navegador (alcançável por JavaScript) e a primeira carga é pesada. Precisaria de CORS na API.
- **Pré-renderização ligada.** A página seria montada antes de existir a conexão, quando o `ProtectedSessionStorage` ainda não pode ser lido. Daria erro ou uma tela "piscando" sem login.
- **Refresh token.** Mais rotas, mais tabela e mais ataques possíveis (roubo do refresh token). Para um sistema interno, entrar de novo a cada hora é aceitável.
- **Tela referenciando o projeto da API.** A tela levaria junto EF Core, Identity e o banco. Um campo renomeado na API compilaria nos dois lados e só quebraria em produção, na leitura do JSON.

## Consequências
- Um campo renomeado na API quebra o `ContratoDaTelaTests` antes de quebrar a tela.
- Os modelos existem em dois lugares (API e tela). É o preço do contrato explícito.
- Cada pessoa usando a tela mantém uma conexão aberta com o servidor. Para dezenas de usuários está ótimo; para milhares, seria preciso medir.
- As chaves do Data Protection ficam na memória do container. Reiniciar a tela desloga todo mundo. Para guardar, montar um volume (futuro).
- Trocar a senha não derruba tokens já emitidos; eles valem até vencer.
