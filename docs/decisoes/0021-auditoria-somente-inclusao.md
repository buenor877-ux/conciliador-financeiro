# ADR 0021. Auditoria explícita e somente inclusão

- **Status:** aceita
- **Data:** 06/12/2026

## Contexto
O RF14 pede registrar quem fez o quê e quando. Um registro de auditoria só tem valor se ninguém conseguir apagá-lo, nem quem tem acesso ao banco pela aplicação.

## Decisão
- **Tabela `auditoria`** com: quando, usuário (id e e-mail), ação, empresa, registro afetado, detalhes e IP.
- **Registro explícito**: o código chama `auditor.Registrar(...)` nas ações importantes (login, usuário criado, acesso dado ou tirado, empresa, conta e importação criadas).
- **Mesma transação da ação**: o registro é gravado no mesmo `SaveChanges`. Ou ficam os dois, ou nenhum.
- **Somente inclusão, garantido pelo banco**: um gatilho (*trigger*) do PostgreSQL recusa `UPDATE`, `DELETE` e `TRUNCATE` na tabela.
- **Sem chave estrangeira**: o registro continua existindo mesmo se o usuário ou a empresa forem apagados. Por isso o e-mail é guardado junto.
- **Login errado também é registrado**, com o motivo real (e-mail inexistente, senha errada, conta bloqueada). Só o Administrador lê.

## Alternativas consideradas
- **Interceptar todo `SaveChanges` e gravar tudo automaticamente.** Registra até o que não interessa e não sabe o "porquê" da ação. Também não registra login, que não muda nenhuma tabela de negócio.
- **Só no log (Serilog).** Log é para diagnóstico e pode ser apagado ou girado; auditoria é prova.
- **Permissão de banco (`REVOKE UPDATE, DELETE`).** Exige um usuário de banco separado só para a API. O gatilho dá o mesmo efeito sem mudar o Docker Compose. Pode ser somado depois.

## Consequências
- Quem cria uma ação nova precisa lembrar de auditar. O teste `AuditoriaTests` cobre as principais.
- Corrigir um registro errado é impossível de propósito: corrige-se com um registro novo.
- A tabela só cresce. Arquivar registros antigos exigirá uma rotina com permissão especial (futuro).
- O dono do banco ainda consegue desligar o gatilho. A proteção é contra a aplicação e contra erro humano, não contra o administrador do servidor.
