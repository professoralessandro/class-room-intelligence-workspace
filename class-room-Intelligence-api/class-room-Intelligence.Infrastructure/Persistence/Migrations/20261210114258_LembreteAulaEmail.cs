using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LembreteAulaEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LembretesAulaEnviados",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AulaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EnviadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LembretesAulaEnviados", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LembretesAulaEnviados_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalSchema: "ESCOLA",
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LembretesAulaEnviados_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LembretesAulaEnviados_AlunoId",
                schema: "ESCOLA",
                table: "LembretesAulaEnviados",
                column: "AlunoId");

            migrationBuilder.CreateIndex(
                name: "IX_LembretesAulaEnviados_AulaId_AlunoId",
                schema: "ESCOLA",
                table: "LembretesAulaEnviados",
                columns: new[] { "AulaId", "AlunoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LembretesAulaEnviados",
                schema: "ESCOLA");
        }
    }
}
