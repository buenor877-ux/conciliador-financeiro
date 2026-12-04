using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conciliador.Api.Dados.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "empresas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    cnpj = table.Column<string>(type: "character(14)", fixedLength: true, maxLength: 14, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_empresas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "contas_bancarias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    banco = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    agencia = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    apelido = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contas_bancarias", x => x.id);
                    table.ForeignKey(
                        name: "fk_contas_bancarias_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "importacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_bancaria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    arquivo_extrato = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    arquivo_lancamentos = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    hash_extrato = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    hash_lancamentos = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    dias_tolerancia = table.Column<int>(type: "integer", nullable: false),
                    similaridade_minima = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    total_movimentos = table.Column<int>(type: "integer", nullable: false),
                    total_lancamentos = table.Column<int>(type: "integer", nullable: false),
                    exatos = table.Column<int>(type: "integer", nullable: false),
                    provaveis = table.Column<int>(type: "integer", nullable: false),
                    pendentes_extrato = table.Column<int>(type: "integer", nullable: false),
                    pendentes_lancamentos = table.Column<int>(type: "integer", nullable: false),
                    total_alertas = table.Column<int>(type: "integer", nullable: false),
                    taxa_automatica = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importacoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_importacoes_contas_bancarias_conta_bancaria_id",
                        column: x => x.conta_bancaria_id,
                        principalTable: "contas_bancarias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacoes_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lancamentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id_externo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lancamentos", x => x.id);
                    table.ForeignKey(
                        name: "fk_lancamentos_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lancamentos_importacoes_importacao_id",
                        column: x => x.importacao_id,
                        principalTable: "importacoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "movimentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id_externo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_movimentos", x => x.id);
                    table.ForeignKey(
                        name: "fk_movimentos_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_movimentos_importacoes_importacao_id",
                        column: x => x.importacao_id,
                        principalTable: "importacoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "alertas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    mensagem = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    movimento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    valor_lancamento = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alertas", x => x.id);
                    table.ForeignKey(
                        name: "fk_alertas_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_alertas_importacoes_importacao_id",
                        column: x => x.importacao_id,
                        principalTable: "importacoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_alertas_lancamentos_lancamento_id",
                        column: x => x.lancamento_id,
                        principalTable: "lancamentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_alertas_movimentos_movimento_id",
                        column: x => x.movimento_id,
                        principalTable: "movimentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "conciliacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    movimento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nivel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    similaridade = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conciliacoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_conciliacoes_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_conciliacoes_importacoes_importacao_id",
                        column: x => x.importacao_id,
                        principalTable: "importacoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_conciliacoes_lancamentos_lancamento_id",
                        column: x => x.lancamento_id,
                        principalTable: "lancamentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_conciliacoes_movimentos_movimento_id",
                        column: x => x.movimento_id,
                        principalTable: "movimentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_alertas_empresa_id",
                table: "alertas",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_alertas_importacao_id",
                table: "alertas",
                column: "importacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_alertas_lancamento_id",
                table: "alertas",
                column: "lancamento_id");

            migrationBuilder.CreateIndex(
                name: "ix_alertas_movimento_id",
                table: "alertas",
                column: "movimento_id");

            migrationBuilder.CreateIndex(
                name: "ix_conciliacoes_empresa_id",
                table: "conciliacoes",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_conciliacoes_importacao_id",
                table: "conciliacoes",
                column: "importacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_conciliacoes_lancamento_id",
                table: "conciliacoes",
                column: "lancamento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conciliacoes_movimento_id",
                table: "conciliacoes",
                column: "movimento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_contas_bancarias_empresa_id_banco_agencia_numero",
                table: "contas_bancarias",
                columns: new[] { "empresa_id", "banco", "agencia", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresas_cnpj",
                table: "empresas",
                column: "cnpj",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacoes_conta_bancaria_id_hash_extrato",
                table: "importacoes",
                columns: new[] { "conta_bancaria_id", "hash_extrato" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacoes_empresa_id_criada_em",
                table: "importacoes",
                columns: new[] { "empresa_id", "criada_em" });

            migrationBuilder.CreateIndex(
                name: "ix_lancamentos_empresa_id",
                table: "lancamentos",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_lancamentos_importacao_id_id_externo",
                table: "lancamentos",
                columns: new[] { "importacao_id", "id_externo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_movimentos_empresa_id",
                table: "movimentos",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_movimentos_importacao_id_id_externo",
                table: "movimentos",
                columns: new[] { "importacao_id", "id_externo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alertas");

            migrationBuilder.DropTable(
                name: "conciliacoes");

            migrationBuilder.DropTable(
                name: "lancamentos");

            migrationBuilder.DropTable(
                name: "movimentos");

            migrationBuilder.DropTable(
                name: "importacoes");

            migrationBuilder.DropTable(
                name: "contas_bancarias");

            migrationBuilder.DropTable(
                name: "empresas");
        }
    }
}
