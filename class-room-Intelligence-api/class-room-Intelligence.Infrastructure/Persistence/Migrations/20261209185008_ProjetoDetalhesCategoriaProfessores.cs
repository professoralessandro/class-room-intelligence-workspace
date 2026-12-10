using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProjetoDetalhesCategoriaProfessores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CargaHoraria",
                schema: "ESCOLA",
                table: "Projetos",
                type: "decimal(6,1)",
                precision: 6,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Categoria",
                schema: "ESCOLA",
                table: "Projetos",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Resumo",
                schema: "ESCOLA",
                table: "Projetos",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CargaHoraria",
                schema: "ESCOLA",
                table: "Aulas",
                type: "decimal(6,1)",
                precision: 6,
                scale: 1,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProjetoProfessores",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjetoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfessorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjetoProfessores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjetoProfessores_Projetos_ProjetoId",
                        column: x => x.ProjetoId,
                        principalSchema: "ESCOLA",
                        principalTable: "Projetos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProjetoProfessores_Usuarios_ProfessorId",
                        column: x => x.ProfessorId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjetoProfessores_ProfessorId",
                schema: "ESCOLA",
                table: "ProjetoProfessores",
                column: "ProfessorId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjetoProfessores_ProjetoId_ProfessorId",
                schema: "ESCOLA",
                table: "ProjetoProfessores",
                columns: new[] { "ProjetoId", "ProfessorId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjetoProfessores",
                schema: "ESCOLA");

            migrationBuilder.DropColumn(
                name: "CargaHoraria",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "Categoria",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "Resumo",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "CargaHoraria",
                schema: "ESCOLA",
                table: "Aulas");
        }
    }
}
