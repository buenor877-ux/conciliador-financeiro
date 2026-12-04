# ADR 0018. Modelo do banco: Guid v7, snake_case e regras garantidas por índice

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O Marco 3 cria as primeiras tabelas. Três escolhas afetam todas elas: o tipo da chave primária, o padrão dos nomes e onde ficam as regras de unicidade.

## Decisão
1. **Chave primária `uuid`**, gerada no C# com `Guid.CreateVersion7()`.
   - A versão 7 começa pela data e hora: os ids saem quase em ordem, e o índice do banco não se fragmenta como com o Guid aleatório (v4).
   - Não revela quantos registros existem (o id `42` revelaria) e pode ser criado antes de gravar.
2. **Nomes em `snake_case`** (`conta_bancaria_id`) pelo pacote `EFCore.NamingConventions`.
   - É o padrão do PostgreSQL: o SQL do Dapper e as consultas do Metabase ficam sem aspas.
3. **Regras de negócio garantidas também por índice único**, não só pelo código:
   - `importacoes (conta_bancaria_id, hash_extrato)`: o mesmo extrato não entra duas vezes (RF06);
   - `conciliacoes (movimento_id)` e `conciliacoes (lancamento_id)`: um-para-um do RF07;
   - `empresas (cnpj)` e `contas_bancarias (empresa_id, banco, agencia, numero)`.
4. **Toda tabela tem `empresa_id`** (RNF02, ADR 0014), mesmo quando daria para descobrir a empresa por outra tabela.

## Alternativas consideradas
- **`int` com autoincremento:** menor, mas expõe a contagem e exige ida ao banco para saber o id.
- **Guid v4:** aleatório, espalha as inserções pelo índice.
- **Nomes em PascalCase (padrão do EF):** exigiria aspas em todo SQL escrito à mão.

## Consequências
- Se duas requisições tentarem gravar o mesmo extrato ao mesmo tempo, o banco recusa a segunda; a API responde 409.
- `empresa_id` repetido ocupa um pouco mais de espaço, em troca de filtros simples e seguros no Marco 4.
