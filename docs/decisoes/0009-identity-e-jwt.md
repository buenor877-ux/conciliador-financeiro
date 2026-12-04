# ADR 0009. Login com ASP.NET Identity e JWT

- **Status:** aceita
- **Data:** 04/12/2026

## Contexto
O sistema tem usuários com perfis diferentes e dados de várias empresas.

## Decisão
- **ASP.NET Identity** para cadastro, senha (com hash) e perfis.
- **JWT** como "crachá" enviado em cada requisição, com prazo de validade.

## Alternativas consideradas
- Keycloak: completo, mas é mais um serviço pesado.
- Entra ID ou Auth0: dependem de serviço externo e podem ter custo.

## Consequências
- O autor aprende como a autenticação funciona por dentro.
- A configuração de segurança é responsabilidade do projeto, com testes.
