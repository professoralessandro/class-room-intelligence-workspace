using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DossieTipos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DossieVocalSecoes_Nome",
                schema: "ESCOLA",
                table: "DossieVocalSecoes");

            migrationBuilder.AddColumn<Guid>(
                name: "DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocalSecoes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocais",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DossieTipos",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TituloDocumento = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Descricao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CategoriaCurso = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Disponivel = table.Column<bool>(type: "bit", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieTipos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalSecoes_DossieTipoId_Nome",
                schema: "ESCOLA",
                table: "DossieVocalSecoes",
                columns: new[] { "DossieTipoId", "Nome" },
                unique: true,
                filter: "[DossieTipoId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocais_DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocais",
                column: "DossieTipoId");

            migrationBuilder.CreateIndex(
                name: "IX_DossieTipos_Codigo",
                schema: "ESCOLA",
                table: "DossieTipos",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DossieTipos_Ordem",
                schema: "ESCOLA",
                table: "DossieTipos",
                column: "Ordem");

            migrationBuilder.AddForeignKey(
                name: "FK_DossieVocais_DossieTipos_DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocais",
                column: "DossieTipoId",
                principalSchema: "ESCOLA",
                principalTable: "DossieTipos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DossieVocalSecoes_DossieTipos_DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocalSecoes",
                column: "DossieTipoId",
                principalSchema: "ESCOLA",
                principalTable: "DossieTipos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DossieVocais_DossieTipos_DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocais");

            migrationBuilder.DropForeignKey(
                name: "FK_DossieVocalSecoes_DossieTipos_DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocalSecoes");

            migrationBuilder.DropTable(
                name: "DossieTipos",
                schema: "ESCOLA");

            migrationBuilder.DropIndex(
                name: "IX_DossieVocalSecoes_DossieTipoId_Nome",
                schema: "ESCOLA",
                table: "DossieVocalSecoes");

            migrationBuilder.DropIndex(
                name: "IX_DossieVocais_DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocais");

            migrationBuilder.DropColumn(
                name: "DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocalSecoes");

            migrationBuilder.DropColumn(
                name: "DossieTipoId",
                schema: "ESCOLA",
                table: "DossieVocais");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalSecoes_Nome",
                schema: "ESCOLA",
                table: "DossieVocalSecoes",
                column: "Nome",
                unique: true);
        }
    }
}
