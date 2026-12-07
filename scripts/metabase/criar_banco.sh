#!/bin/sh
# Prepara o PostgreSQL para o Metabase (ADR 0026). Roda a cada "docker compose up" e pode repetir.
#   metabase_app:     dono do banco "metabase", onde o Metabase guarda as próprias configurações.
#   metabase_leitura: o que o Metabase usa para ler os dados. Só enxerga o esquema "paineis".
set -eu

psql -v ON_ERROR_STOP=1 -v senha_app="$METABASE_BANCO_SENHA" -v senha_leitura="$METABASE_LEITURA_SENHA" <<'SQL'
SELECT 'CREATE ROLE metabase_app LOGIN'
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'metabase_app') \gexec
SELECT 'CREATE ROLE metabase_leitura LOGIN'
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'metabase_leitura') \gexec
ALTER ROLE metabase_app PASSWORD :'senha_app';
ALTER ROLE metabase_leitura PASSWORD :'senha_leitura';

SELECT 'CREATE DATABASE metabase OWNER metabase_app'
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'metabase') \gexec

-- As visões são criadas pelas migrations da API; a permissão vale também para as que vierem depois.
CREATE SCHEMA IF NOT EXISTS paineis;
GRANT USAGE ON SCHEMA paineis TO metabase_leitura;
ALTER DEFAULT PRIVILEGES IN SCHEMA paineis GRANT SELECT ON TABLES TO metabase_leitura;
GRANT SELECT ON ALL TABLES IN SCHEMA paineis TO metabase_leitura;
SQL
echo "Banco do Metabase pronto."
