using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conciliador.Api.Dados.Migrations
{
    /// <summary>
    /// O que o Metabase pode ler (ADR 0026): só o esquema "paineis". O usuário dele não alcança
    /// as tabelas, então não vê usuários, senhas nem auditoria. Escrita à mão: são só visões em SQL.
    /// </summary>
    [DbContext(typeof(ConciliadorDbContext))]
    [Migration("20261207150000_Paineis")]
    public partial class Paineis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SCHEMA IF NOT EXISTS paineis;");

            // Mesma regra do fechamento: a linha repetida em dois extratos da conta conta uma vez.
            migrationBuilder.Sql("""
                CREATE VIEW paineis.movimentos AS
                SELECT DISTINCT ON (i.conta_bancaria_id, m.data, m.valor, m.id_externo, m.descricao)
                       i.empresa_id::text AS empresa,
                       m.data,
                       to_char(m.data, 'YYYY-MM') AS mes,
                       m.valor,
                       GREATEST(m.valor, 0) AS entrada,
                       GREATEST(-m.valor, 0) AS saida,
                       CASE c.situacao WHEN 'Conciliada' THEN 'Conciliado'
                                       WHEN 'Sugerida' THEN 'A confirmar'
                                       ELSE 'Sem par' END AS situacao,
                       COALESCE(g.nome, 'Sem categoria') AS categoria
                FROM public.movimentos m
                JOIN public.importacoes i ON i.id = m.importacao_id
                LEFT JOIN public.conciliacoes c ON c.movimento_id = m.id
                LEFT JOIN public.categorizacoes k ON k.movimento_id = m.id
                LEFT JOIN public.categorias g ON g.id = k.categoria_id
                WHERE i.estado = 'Concluida'
                ORDER BY i.conta_bancaria_id, m.data, m.valor, m.id_externo, m.descricao,
                         (c.situacao = 'Conciliada') DESC NULLS LAST, (c.id IS NULL),
                         (k.origem = 'Manual') DESC NULLS LAST, (k.movimento_id IS NULL), i.criada_em DESC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("DROP SCHEMA paineis CASCADE;");
    }
}
