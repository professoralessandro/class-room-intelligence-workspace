using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProfessoresDaAulaEResponsavel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ResponsavelProfessorId",
                schema: "ESCOLA",
                table: "Projetos",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AulaProfessores",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AulaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfessorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaProfessores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaProfessores_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalSchema: "ESCOLA",
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AulaProfessores_Usuarios_ProfessorId",
                        column: x => x.ProfessorId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AulaProfessores_AulaId_ProfessorId",
                schema: "ESCOLA",
                table: "AulaProfessores",
                columns: new[] { "AulaId", "ProfessorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AulaProfessores_ProfessorId",
                schema: "ESCOLA",
                table: "AulaProfessores",
                column: "ProfessorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AulaProfessores",
                schema: "ESCOLA");

            migrationBuilder.DropColumn(
                name: "ResponsavelProfessorId",
                schema: "ESCOLA",
                table: "Projetos");
        }
    }
}
