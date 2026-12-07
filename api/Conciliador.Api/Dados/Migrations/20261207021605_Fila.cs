using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conciliador.Api.Dados.Migrations
{
    /// <inheritdoc />
    public partial class Fila : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_importacoes_conta_bancaria_id_hash_extrato",
                table: "importacoes");

            migrationBuilder.AddColumn<string>(
                name: "erro",
                table: "importacoes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "estado",
                table: "importacoes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Concluida");

            migrationBuilder.CreateTable(
                name: "relatorios_diarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dia = table.Column<DateOnly>(type: "date", nullable: false),
                    importacoes = table.Column<int>(type: "integer", nullable: false),
                    falhas = table.Column<int>(type: "integer", nullable: false),
                    a_confirmar = table.Column<int>(type: "integer", nullable: false),
                    pendentes_extrato = table.Column<int>(type: "integer", nullable: false),
                    pendentes_lancamentos = table.Column<int>(type: "integer", nullable: false),
                    gerado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_relatorios_diarios", x => x.id);
                    table.ForeignKey(
                        name: "fk_relatorios_diarios_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_importacoes_conta_bancaria_id_hash_extrato",
                table: "importacoes",
                columns: new[] { "conta_bancaria_id", "hash_extrato" },
                unique: true,
                filter: "estado <> 'Falhou'");

            migrationBuilder.CreateIndex(
                name: "ix_relatorios_diarios_empresa_id_dia",
                table: "relatorios_diarios",
                columns: new[] { "empresa_id", "dia" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "relatorios_diarios");

            migrationBuilder.DropIndex(
                name: "ix_importacoes_conta_bancaria_id_hash_extrato",
                table: "importacoes");

            migrationBuilder.DropColumn(
                name: "erro",
                table: "importacoes");

            migrationBuilder.DropColumn(
                name: "estado",
                table: "importacoes");

            migrationBuilder.CreateIndex(
                name: "ix_importacoes_conta_bancaria_id_hash_extrato",
                table: "importacoes",
                columns: new[] { "conta_bancaria_id", "hash_extrato" },
                unique: true);
        }
    }
}
