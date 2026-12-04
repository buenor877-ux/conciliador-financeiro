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

## API do sistema (C#)

Documentação interativa em **http://localhost:5100/scalar** (com `docker compose up -d --build`).

| Método | Rota | O que faz |
|---|---|---|
| POST | `/empresas` | cadastra empresa (`nome`, `cnpj` com ou sem pontuação) |
| GET | `/empresas`, `/empresas/{id}` | lista / busca |
| POST | `/empresas/{empresaId}/contas` | cadastra conta (`banco` 3 dígitos, `agencia`, `numero`, `apelido`) |
| GET | `/empresas/{empresaId}/contas` | lista as contas |
| POST | `/empresas/{empresaId}/contas/{contaId}/importacoes` | envia `Extrato` e `Lancamentos` (multipart) e concilia |
| GET | `/empresas/{empresaId}/importacoes` | lista as importações |
| GET | `.../importacoes/{id}` | resumo |
| GET | `.../importacoes/{id}/conciliacoes` | pares exatos e prováveis |
| GET | `.../importacoes/{id}/pendencias` | linhas sem par |
| GET | `.../importacoes/{id}/alertas` | alertas |

Respostas de erro no padrão **ProblemDetails** (RFC 9457):

| Código | Quando |
|---|---|
| 400 | dado inválido (CNPJ, extensão do arquivo, parâmetro fora da faixa); lista os campos com erro |
| 404 | empresa, conta ou importação não existe (ou é de outra empresa) |
| 409 | CNPJ ou conta repetidos; extrato já importado nesta conta |
| 422 | o motor recusou o arquivo (ex.: OFX sem transações) |
| 503 | o motor está fora do ar |
