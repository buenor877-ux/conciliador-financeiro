# 05. Formatos de arquivo e das APIs

## Extrato bancário

### OFX (versão 1, SGML)
O formato que os bancos brasileiros exportam. O motor lê de cada `<STMTTRN>`:

| Tag | Uso | Obrigatória |
|---|---|---|
| `DTPOSTED` | data: só os 8 primeiros dígitos (`AAAAMMDD`), sem fuso (ADR 0015) | sim |
| `TRNAMT` | valor; negativo = saída | sim |
| `FITID` | identificador do movimento | não (gera `E1`, `E2`...) |
| `MEMO` ou `NAME` | descrição | não |

### CSV
```
data;descricao;valor
05/11/2026;Pix recebido de Ana;1.234,56
06/11/2026;Tarifa pacote;-49,90
```
- Separador `;` ou `,` (detectado pela primeira linha).
- Data `dd/mm/aaaa`. Valor no formato brasileiro (`1.234,56`) ou com ponto (`1234.56`). Negativo = saída.
- Codificação UTF-8 ou Windows-1252. Nomes de coluna sem diferença de maiúscula ou acento (`Descrição` = `descricao`).
- Coluna `id` opcional. Se existir, **não pode repetir** (o id identifica a linha no banco).

## Lançamentos do financeiro
Excel (`.xlsx`) ou CSV, com as colunas `data`, `descricao`, `valor` e `id` (opcional). Mesmas regras do CSV acima. No Excel, a data pode ser uma célula de data.

**Sinal do valor:** recebimento positivo, pagamento negativo (igual ao extrato).

## API do motor

### `POST /conciliar`
Envio `multipart/form-data`:

| Campo | Tipo |
|---|---|
| `extrato` | arquivo `.ofx` ou `.csv` |
| `lancamentos` | arquivo `.xlsx` ou `.csv` |
| `dias_tolerancia` (query, opcional) | 0 a 15; padrão 3 |
| `similaridade_minima` (query, opcional) | 0 a 100; padrão 60 |

Resposta (resumida):
```json
{
  "resumo": {"movimentos_extrato": 96, "lancamentos": 93, "exatos": 71, "provaveis": 18,
             "pendentes_extrato": 7, "pendentes_lancamentos": 4, "alertas": 10,
             "taxa_automatica": 0.9271},
  "pares": [{"nivel": "provavel", "extrato_id": "AUR00004", "lancamento_id": "L0003",
             "data_extrato": "2026-11-02", "data_lancamento": "2026-11-01", "valor": "1174.95",
             "descricao_extrato": "PIX REC LUAN MOREIRA",
             "descricao_lancamento": "Recebimento cliente Luan Moreira - NF 512",
             "similaridade": 100.0}],
  "alertas": [{"tipo": "duplicidade", "mensagem": "...", "extrato_id": "AUR00031",
               "lancamento_id": null, "data": "2026-11-09", "valor": "-1993.14",
               "descricao": "PIX ENV LOPES S.A."}],
  "movimentos": [{"id": "AUR00001", "data": "2026-11-01", "valor": "2686.71",
                  "descricao": "PIX REC VALENTINA VIEIRA"}],
  "lancamentos": [{"id": "L0001", "data": "2026-11-01", "valor": "2686.71",
                   "descricao": "Recebimento cliente Valentina Vieira - NF 828"}]
}
```
- **Valores sempre como texto** com ponto decimal (ADR 0016).
- Tipos de alerta: `duplicidade`, `sem_lancamento`, `sem_movimento`, `valor_divergente`.
- `movimentos` e `lancamentos`: **todas** as linhas lidas dos dois arquivos. A API C# grava essas linhas no banco (o motor não grava nada).

Erros: `422` arquivo ou parâmetro inválido; `413` arquivo maior que 10 MB.

### `POST /categorizar`
JSON com `exemplos` (as correções: `descricao`, `entrada`, `categoria`) e `linhas` (`id`, `descricao`, `entrada`). `entrada` = dinheiro entrando.

Resposta: `{"sugestoes": [{"id": "...", "categoria": "...", "confianca": 89.6}]}`. Linha sem nada parecido não aparece na resposta (ADR 0025).

## API do sistema (C#)

Documentação interativa em **http://localhost:5100/scalar** (com `docker compose up -d --build`).

**Login:** `POST /auth/login` devolve um token. As outras rotas pedem o cabeçalho `Authorization: Bearer <token>`.
Perfis: **Adm** = Administrador, **Ana** = Analista, **Lei** = Leitor. "Suas empresas" = empresas a que o usuário tem acesso (o Administrador tem todas).

| Método | Rota | O que faz | Quem pode |
|---|---|---|---|
| POST | `/auth/login` | entra com `email` e `senha`; devolve `token`, `expiraEm`, `perfil`, `nome` | qualquer um |
| GET | `/auth/eu` | dados do usuário logado e as empresas que ele vê | logado |
| POST | `/auth/senha` | troca a própria senha (`senhaAtual`, `novaSenha`); 204 | logado |
| POST | `/usuarios` | cria usuário (`nome`, `email`, `senha`, `perfil`) | Adm |
| GET | `/usuarios` | lista usuários, perfil e empresas de cada um | Adm |
| PUT | `/usuarios/{usuarioId}/empresas/{empresaId}` | dá acesso à empresa | Adm |
| DELETE | `/usuarios/{usuarioId}/empresas/{empresaId}` | tira o acesso (vale na hora) | Adm |
| GET | `/auditoria?empresa=&acao=&limite=100` | trilha de auditoria, do mais novo ao mais antigo | Adm |
| POST | `/empresas` | cadastra empresa (`nome`, `cnpj` com ou sem pontuação) | Adm |
| GET | `/empresas`, `/empresas/{empresaId}` | lista / busca | suas empresas |
| POST | `/empresas/{empresaId}/contas` | cadastra conta (`banco` 3 dígitos, `agencia`, `numero`, `apelido`) | Adm, Ana |
| GET | `/empresas/{empresaId}/contas` | lista as contas | suas empresas |
| POST | `/empresas/{empresaId}/contas/{contaId}/importacoes` | envia `Extrato` e `Lancamentos` (multipart) e concilia: 201, ou **202** se foi para a fila | Adm, Ana |
| GET | `/empresas/{empresaId}/importacoes` | lista as importações | suas empresas |
| GET | `.../importacoes/{id}` | resumo, com `estado` (`Concluida`, `NaFila`, `Falhou`) e `erro` | suas empresas |
| GET | `.../importacoes/{id}/conciliacoes` | pares exatos, prováveis e à mão; cada par traz `valor` (extrato), `valorLancamento`, `movimentoId` e `lancamentoId` | suas empresas |
| POST | `.../importacoes/{id}/conciliacoes/{conciliacaoId}/confirmar` | confirma um par provável (Sugerida → Conciliada); 204 | Adm, Ana |
| DELETE | `.../importacoes/{id}/conciliacoes/{conciliacaoId}` | rejeita um provável ou desfaz um par; as linhas voltam para os pendentes; 204 | Adm, Ana |
| POST | `.../importacoes/{id}/conciliacoes` | concilia à mão (`movimentoId`, `lancamentoId`), nível `Manual`; valores podem ser diferentes; 201 | Adm, Ana |
| POST | `.../importacoes/{id}/conciliacoes/confirmar-todas` | confirma todos os prováveis de uma vez; devolve `confirmadas` | Adm, Ana |
| GET | `.../importacoes/{id}/pendencias` | linhas sem par | suas empresas |
| GET | `.../importacoes/{id}/alertas` | alertas; `resolvido` = a linha sem par já foi conciliada à mão | suas empresas |
| GET | `/empresas/{empresaId}/relatorios-diarios` | últimos 30 relatórios diários: `dia`, `importacoes`, `falhas`, `aConfirmar`, `pendentesExtrato`, `pendentesLancamentos`, `geradoEm` | suas empresas |
| GET | `/empresas/{empresaId}/fechamentos` | meses que têm extrato (`2026-11`) | suas empresas |
| GET | `/empresas/{empresaId}/fechamentos/resumo?mes=AAAA-MM` | totais do mês, por conta e por categoria; sem `mes`, o mais recente | suas empresas |
| GET | `/empresas/{empresaId}/fechamentos/excel?mes=AAAA-MM` | planilha com o resumo e todas as linhas; 422 acima de 100 mil linhas | suas empresas |
| GET | `/empresas/{empresaId}/fechamentos/pdf?mes=AAAA-MM` | PDF com o resumo e as pendências (até 500 linhas por lista) | suas empresas |
| POST | `/empresas/{empresaId}/importacoes/{id}/alertas/{alertaId}/explicacao` | o assistente explica o alerta (dados pessoais mascarados); 503 sem a chave do Gemini | Administrador, Analista |
| GET | `/empresas/{empresaId}/painel` | `endereco` assinado do painel do Metabase (30 minutos); nulo se indisponível | suas empresas |
| GET | `/empresas/{empresaId}/categorias` | lista as categorias | suas empresas |
| POST | `/empresas/{empresaId}/categorias` | cria categoria (`nome`) | Adm, Ana |
| GET | `/empresas/{empresaId}/regras` | lista as regras | suas empresas |
| POST | `/empresas/{empresaId}/regras` | cria regra (`texto` com 3 ou mais caracteres, `categoriaId`) | Adm, Ana |
| DELETE | `/empresas/{empresaId}/regras/{regraId}` | remove a regra | Adm, Ana |
| GET | `.../importacoes/{id}/movimentos` | linhas do extrato com `categoria`, `origem` (`Manual`, `Regra`, `Sugestao`) e `confianca` | suas empresas |
| POST | `.../importacoes/{id}/categorizar` | aplica de novo regras e sugestões; devolve `porRegra`, `sugeridas`, `sugestoesIndisponiveis` | Adm, Ana |
| PUT | `.../importacoes/{id}/movimentos/{movimentoId}/categoria` | escolhe a categoria (`categoriaId`); o sistema aprende | Adm, Ana |
| DELETE | `.../importacoes/{id}/movimentos/{movimentoId}/categoria` | desfaz a escolha manual | Adm, Ana |
| GET | `/saude` | a API está no ar? | qualquer um |

Respostas de erro no padrão **ProblemDetails** (RFC 9457):

| Código | Quando |
|---|---|
| 400 | dado inválido (CNPJ, extensão do arquivo, parâmetro fora da faixa, senha fraca); lista os campos com erro |
| 401 | sem token, token vencido ou adulterado; login errado (mensagem sempre igual) |
| 403 | o perfil não permite a ação (ex.: Leitor tentando gravar) |
| 404 | empresa, conta ou importação não existe, **ou o usuário não tem acesso à empresa** |
| 409 | CNPJ, conta ou e-mail repetidos; extrato já importado nesta conta; par já confirmado; linha que já está em outro par |
| 422 | o motor recusou o arquivo (ex.: OFX sem transações) |
| 503 | o motor ou a fila está fora do ar |

## Mensagens da fila (importações grandes, ADR 0023)

JSON compactado com **gzip**. O `correlation_id` da mensagem é o id da importação.

| Fila | Quem publica | Quem lê | Conteúdo |
|---|---|---|---|
| `conciliacao.pedidos` | API | `motor-fila` | `extrato` e `lancamentos` (`nome`, `conteudo` em base64), `dias_tolerancia`, `similaridade_minima` |
| `conciliacao.resultados` | `motor-fila` | API | `{"situacao": "ok", "resultado": ...}` (o mesmo JSON do `POST /conciliar`) ou `{"situacao": "erro", "erro": "..."}` |
| `conciliacao.mortas` | RabbitMQ | API | mensagens que falharam 3 vezes; a importação vira `Falhou` |
