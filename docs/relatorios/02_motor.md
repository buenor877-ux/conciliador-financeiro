# Relatório 02. Motor de conciliação

- **Data:** 04/12/2026
- **Branch:** `marco-2/motor`
- **Marco:** 2

## 1. O que foi feito
- **Gerador de dados fictícios** (`ficticio.py`): 3 bancos fictícios (Aurora e Horizonte em OFX, Litoral em CSV), cada um com cerca de 93 lançamentos e 96 movimentos de novembro de 2026. Problemas colocados de propósito: 2 duplicidades, 4 tarifas, 3 recebimentos que não ocorreram e 1 valor divergente. Guarda o **gabarito** de cada par.
- **Leitores** (`leitores.py`): OFX (leitor próprio), CSV e Excel, todos convertidos para o mesmo formato (`id`, `data`, `valor` em centavos, `descricao`).
- **Conciliação** (`conciliacao.py`): 3 níveis (exato, provável, pendente) e 4 tipos de alerta.
- **Rota `POST /conciliar`** (`app.py`): recebe os dois arquivos e devolve resumo, pares e alertas.
- **48 testes**, cobertura de 99%.
- Documentos: `docs/05_formatos.md` e os ADRs 0015, 0016 e 0017.

## 2. Resultado com os dados fictícios
| Banco | Taxa automática | Pares certos (gabarito) | Alertas certos |
|---|---|---|---|
| Aurora (OFX) | 92,7% | 89 de 89 | 10 de 10 |
| Horizonte (OFX) | 92,7% | 89 de 89 | 10 de 10 |
| Litoral (CSV) | 92,7% | 89 de 89 | 10 de 10 |

Meta da visão: 80% ou mais. Os 7,3% restantes são justamente os problemas colocados de propósito.

## 3. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| Polars | Biblioteca de tabelas (DataFrame), mais rápida que o pandas | Ler CSV e Excel, cruzar extrato com lançamentos | `leitores.py`, `conciliacao.py` |
| `join` | Juntar duas tabelas por uma coluna | Achar candidatos com o mesmo valor | `_candidatos()` |
| `join(how="cross")` | Todas as combinações de linhas | Achar valores divergentes (valor diferente, mesmo nome) | `_divergencias_de_valor()` |
| fastexcel | Leitor de Excel usado pelo Polars | Abrir o `.xlsx` de lançamentos | `pl.read_excel()` |
| rapidfuzz | Mede de 0 a 100 o quanto dois textos se parecem | Nível "provável" e detecção de duplicidade | `_similaridade()` |
| `token_set_ratio` | Compara as palavras sem ligar para ordem e sobras | "MARIA S" × "MARIA SILVA" = alto | `_similaridade()` |
| Expressão regular (`re`) | Padrão para achar texto | Ler as tags do OFX | `leitores.py` |
| `Decimal` | Número decimal exato do Python | Converter valores sem erro de centavo | `dinheiro.py` |
| Faker | Gera nomes, empresas e CPFs falsos | Dados fictícios realistas | `ficticio.py` |
| xlsxwriter | Escreve arquivos Excel | Planilha de lançamentos de exemplo | `ficticio.py` |
| `UploadFile` (FastAPI) | Recebe arquivos enviados | `POST /conciliar` | `app.py` |
| `pytest.mark.parametrize` | Roda o mesmo teste com várias entradas | Testar os 3 bancos e vários valores | `tests/` |
| uv_build | Empacotador do uv | Instala o motor na `.venv` para o comando do gerador funcionar | `pyproject.toml` |

## 4. Decisões
- **Leitor de OFX próprio (ADR 0015).** O `ofxtools` converte a data para UTC: `10/11` sem horário virava `09/11 às 21h` em Brasília. Para conciliação, um dia errado estraga o par.
- **Valores em centavos inteiros (ADR 0016).** `R$ 15,00 = 1500`. Comparação exata e rápida. A API devolve valor como texto (`"1500.00"`), para o C# converter direto para `decimal`.
- **Escolha gulosa um-para-um.** Os candidatos são ordenados por similaridade (maior primeiro) e depois por distância de dias (menor primeiro). Cada movimento e cada lançamento só é usado uma vez. É isso que permite detectar duplicidade.
- **Exato não exige descrição parecida.** Mesmo valor e mesma data basta. Mas, se houver mais de um candidato, a descrição desempata (ex.: dois salários iguais no mesmo dia).
- **Duplicidade só para saídas.** Receber duas vezes do mesmo cliente é comum (duas notas); pagar duas vezes o mesmo fornecedor no mesmo valor é o erro que interessa.
- **Divergência de valor limitada a 10%.** Diferença maior com o mesmo nome provavelmente é outro pagamento, não erro de digitação.
- **Gabarito no gerador.** O teste confere **cada par** contra a verdade, não só a quantidade.
- **Motor virou pacote instalável (`uv_build`).** Antes (relatório 01) era `package = false`. Mudou para o comando `python -m motor.ficticio` funcionar sem ajuste de caminho.
- **`uv run python -m pytest` no Windows.** O Controle Inteligente de Aplicativos bloqueia o `pytest.exe`; chamando pelo Python funciona.

## 4.1 Análise do SonarCloud no PR #2
A primeira análise reprovou com 2 apontamentos. Os dois foram corrigidos:

| Apontamento | Tipo | O que significa | Correção |
|---|---|---|---|
| `dinheiro.py`: acesso a atributo de um valor que pode ser `None` (S2259) | bug | O Sonar não garantiu que `Decimal / 100` devolve um `Decimal` antes de chamar `.quantize()` | troca da divisão por `Decimal.scaleb(-2)`, que só desloca a vírgula; mais simples e sem divisão |
| `ficticio.py`: path traversal pelo argumento `--saida` (S8707) | vulnerabilidade | Quem roda o comando poderia mandar escrever em qualquer pasta do computador (ex.: `C:\Windows`) | função `pasta_segura()`: só aceita pastas dentro do repositório ou na pasta temporária; teste novo prova que recusa as outras |

**Ponto de estudo:** o Sonar seguiu o caminho do dado desde o argumento da linha de comando até a escrita do arquivo. Isso se chama **análise de fluxo (taint analysis)**: dado de fora = não confiável até ser validado.

## 5. Como conferir
```powershell
cd C:\Users\User\Documents\conciliador_Financeiro\motor
python -m uv sync
python -m uv run python -m pytest --cov
```
Deve mostrar `48 passed` e cobertura de 99%.

Para ver a API funcionando:
```powershell
python -m uv run python -m uvicorn motor.app:app --port 8000
```
Abra http://localhost:8000/docs, clique em **POST /conciliar** → **Try it out**, envie `dados_exemplo/extrato_banco_aurora.ofx` e `dados_exemplo/lancamentos_banco_aurora.xlsx` e clique em **Execute**. Pare com `Ctrl+C`.

## 6. Perguntas para estudo
1. Por que guardar dinheiro como inteiro em centavos, e não como `float`? Mostre um exemplo de erro do `float`.
2. Na escolha gulosa, por que ordenar primeiro por similaridade e só depois por dias?
3. Por que a regra "um-para-um" é o que permite detectar o pagamento em duplicidade?
4. O que o `join` por `valor` faz em `_candidatos()`? Por que não usar `cross` ali também?
5. Qual a diferença entre testar "o motor achou 2 duplicidades" e testar "cada par encontrado é o par verdadeiro"? Qual pega mais erros?
6. Por que o leitor de OFX usa só os 8 primeiros dígitos de `DTPOSTED`?
7. O que é path traversal? Por que `pasta_segura()` usa `resolve()` antes de comparar as pastas?
