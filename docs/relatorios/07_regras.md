# Relatório 07. Regras inteligentes

- **Data:** 07/12/2026
- **Branch:** `marco-7/regras`
- **Marco:** 7

## 1. O que foi feito
- **Categorias** por empresa. Toda empresa começa com 7: Vendas e recebimentos, Fornecedores, Salários, Tarifas bancárias, Impostos, Aluguel e contas fixas, Outras. Dá para criar outras.
- Cada **linha do extrato** pode ter uma categoria. Ela vem de 3 lugares, nesta ordem de força:
  1. **à mão** (você escolheu);
  2. **regra** (RF09): "se a descrição contém `IOF`, é Impostos";
  3. **sugerida** (RF10): aprendida com o que você já corrigiu.
- **Tela:**
  - aba **Categorias** no painel: escolher a categoria, confirmar uma sugestão, filtrar "sem categoria" ou "sugeridas", e "Aplicar regras e sugestões";
  - área **Categorias e regras** na página da empresa.
- **Motor:** rota nova `POST /categorizar`, com scikit-learn.
- **9 rotas novas na API**, agora são 33.
- **4 ações novas na auditoria:** categoria criada, categoria corrigida, regra criada, regra removida.
- **Testes:** motor 73 (cobertura 99%), API 114, tela 60. Todos passaram.
- Documentos: ADR 0025; `03_arquitetura.md`, `04_marcos.md` e `05_formatos.md` atualizados.

## 2. O "Pronto quando" e a prova
> Depois de corrigir a categoria de um tipo de lançamento, o sistema passa a sugerir sozinho.

Feito de verdade, com Docker Compose:

1. Importei o extrato do **Banco Aurora**. Nenhuma linha tinha categoria.
2. Na tela, escolhi **1 vez** a categoria de `TARIFA PACOTE SERVICOS` e **1 vez** a de `PIX ENV ENERGIA ELETRICA`.
3. Criei a regra `IOF` → Impostos.
4. Importei o extrato do **Banco Horizonte**, de outro banco:

| Linha | Categoria que apareceu | Como |
|---|---|---|
| `TARIFA PACOTE SERVICOS` | Tarifas bancárias | sugerida, 100% |
| `PAGTO ENERGIA ELETRICA` | Aluguel e contas fixas | sugerida, 90% (escrita de outro jeito) |
| `IOF` | Impostos | regra |
| `TAR TED ENVIADA` | nenhuma | não é parecida o bastante: o sistema não chuta |

**Com 50 mil linhas:** corrigir uma linha levou 2,7 segundos e gerou 266 sugestões. As categorias aparecem 8,5 segundos depois dos números.

## 3. Problemas encontrados e corrigidos
- **Um teste de segurança falhou** quando entraram as rotas novas. Ele percorre todas as rotas de empresa e confere que quem é de fora não entra. Ele não conhecia os ids novos. Acrescentei os dois; as rotas estavam protegidas.
- **Os scripts de teste (`.ps1`) podiam esconder erros.** O Git grava o arquivo com a quebra de linha do Windows, e o Linux do container lia o caractere extra como um comando. Os 2 scripts agora tiram esse caractere antes de enviar.
- **A imagem Docker do motor carregava 432 MB de cache de instalação.** Desliguei o cache: de 1,5 GB para 938 MB.

## 4. Tecnologias
| Tecnologia | O que é | Para que serve aqui | Onde está |
|---|---|---|---|
| scikit-learn | Biblioteca de aprendizado de máquina | Comparar descrições | `motor/src/motor/categorias.py` |
| TF-IDF | Transforma texto em números; o que é raro pesa mais | `LOPES` pesa mais que `PIX ENV` | idem |
| Pedaços de palavras (n-gramas) | `TARIFA` vira `TAR`, `ARI`, `RIF`... | Reconhecer abreviações e variações | idem |
| Similaridade do cosseno | Nota de 0 a 1 entre dois textos | Decidir se é "parecido o bastante" (0,5) | idem |
| Vizinhos mais próximos | As correções mais parecidas votam | Escolher a categoria | idem |
| Pydantic | Validação de dados no Python | Recusar pedido incompleto ou grande demais | `motor/src/motor/app.py` |
| `SELECT ... FOR UPDATE` | Trava uma linha do banco | Duas pessoas não categorizam a mesma importação ao mesmo tempo | `ServicoDeCategorizacao.cs` |

## 5. Decisões
- **A categoria é da linha do extrato, não do lançamento do financeiro.** Assim as tarifas, que não têm lançamento, também ganham categoria.
- **Vizinho mais próximo, e não um classificador treinado (ADR 0025).** Aprende com 1 exemplo e sabe dizer "não sei".
- **Nenhum modelo é guardado.** O motor treina na hora, só com as correções daquela empresa.
- **Só o que você escolhe à mão ensina.** Assim uma sugestão errada não se reforça sozinha.

## 6. Limites conhecidos
- **`PIX ENV <nome>` não se espalha para outros nomes.** Corrigir o pagamento de um fornecedor não categoriza os outros. Use uma regra.
- **Várias correções diferentes para o mesmo texto:** vence a maioria, não a mais nova.
- **A regra não olha entrada ou saída**, só o texto.
- **Não dá para apagar nem renomear uma categoria** pela tela.
- **Os lançamentos do financeiro não têm categoria.**
- **Os 50% de semelhança são fixos.** Foram conferidos com os dados fictícios, não com dados reais.
- **Num extrato grande, as categorias chegam alguns segundos depois.** Se a aba estiver vazia, troque de aba e volte.

## 7. Como conferir
### 7.1 Subir o sistema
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
Deve mostrar 2 linhas `Passed!`: uma com **114** (API) e outra com **60** (tela).

```powershell
.\scripts\testar_motor.ps1
```
Deve mostrar **73 passed**.

### 7.3 Ver o sistema aprendendo
1. Abra http://localhost:5200, entre e abra uma empresa.
2. Cadastre 2 contas novas.
3. Na 1ª conta, envie `dados_exemplo/extrato_banco_aurora.ofx` e `dados_exemplo/lancamentos_banco_aurora.xlsx`.
4. No painel, aba **Categorias**: escolha "Tarifas bancárias" para `TARIFA PACOTE SERVICOS`.
5. Volte à empresa. Na 2ª conta, envie os 2 arquivos do **banco_horizonte**.
6. Na aba **Categorias**, filtre "Só as sugeridas". A tarifa deve aparecer como "sugerida 100%".

## 8. Perguntas para estudo
1. Por que "PIX ENV" pesa pouco na comparação, sem ninguém ter escrito isso no código?
2. O que aconteceria se o limite de semelhança fosse 0,1? E 0,95?
3. Por que as sugestões não viram exemplo para as próximas sugestões?
4. Por que carregar um arquivo `pickle` de origem desconhecida é perigoso?
5. Por que a categoria fica numa tabela separada, e não numa coluna do movimento?
6. Duas pessoas corrigem linhas da mesma importação ao mesmo tempo. O que o `FOR UPDATE` faz?
