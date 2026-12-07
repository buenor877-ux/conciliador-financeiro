using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conciliador.Api.Dados.Migrations
{
    /// <inheritdoc />
    public partial class Categorias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categorias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categorias", x => x.id);
                    table.ForeignKey(
                        name: "fk_categorias_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "categorizacoes",
                columns: table => new
                {
                    movimento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    confianca = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categorizacoes", x => x.movimento_id);
                    table.ForeignKey(
                        name: "fk_categorizacoes_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_categorizacoes_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_categorizacoes_importacoes_importacao_id",
                        column: x => x.importacao_id,
                        principalTable: "importacoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_categorizacoes_movimentos_movimento_id",
                        column: x => x.movimento_id,
                        principalTable: "movimentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "regras_categoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    texto = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_regras_categoria", x => x.id);
                    table.ForeignKey(
                        name: "fk_regras_categoria_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_regras_categoria_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categorias_empresa_id_nome",
                table: "categorias",
                columns: new[] { "empresa_id", "nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categorizacoes_categoria_id",
                table: "categorizacoes",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_categorizacoes_empresa_id_origem",
                table: "categorizacoes",
                columns: new[] { "empresa_id", "origem" });

            migrationBuilder.CreateIndex(
                name: "ix_categorizacoes_importacao_id",
                table: "categorizacoes",
                column: "importacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_regras_categoria_categoria_id",
                table: "regras_categoria",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_regras_categoria_empresa_id_texto",
                table: "regras_categoria",
                columns: new[] { "empresa_id", "texto" },
                unique: true);

            // As empresas que já existem ganham as categorias padrão (as novas ganham ao serem criadas).
            migrationBuilder.Sql("""
                INSERT INTO categorias (id, empresa_id, nome, criada_em)
                SELECT gen_random_uuid(), e.id, padrao.nome, now()
                FROM empresas e
                CROSS JOIN (VALUES
                    ('Vendas e recebimentos'), ('Fornecedores'), ('Salários'), ('Tarifas bancárias'),
                    ('Impostos'), ('Aluguel e contas fixas'), ('Outras')) AS padrao(nome);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "categorizacoes");

            migrationBuilder.DropTable(
                name: "regras_categoria");

            migrationBuilder.DropTable(
                name: "categorias");
        }
    }
}
