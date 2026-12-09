using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UsuarioFotoEProjetos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FotoFileId",
                schema: "USUARIO",
                table: "Usuarios",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AlunoProjetos",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjetoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataEntrada = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlunoProjetos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AlunoProjetos_Projetos_ProjetoId",
                        column: x => x.ProjetoId,
                        principalSchema: "ESCOLA",
                        principalTable: "Projetos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AlunoProjetos_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AlunoProjetos_AlunoId",
                schema: "ESCOLA",
                table: "AlunoProjetos",
                column: "AlunoId");

            migrationBuilder.CreateIndex(
                name: "IX_AlunoProjetos_ProjetoId_AlunoId",
                schema: "ESCOLA",
                table: "AlunoProjetos",
                columns: new[] { "ProjetoId", "AlunoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AlunoProjetos",
                schema: "ESCOLA");

            migrationBuilder.DropColumn(
                name: "FotoFileId",
                schema: "USUARIO",
                table: "Usuarios");
        }
    }
}
