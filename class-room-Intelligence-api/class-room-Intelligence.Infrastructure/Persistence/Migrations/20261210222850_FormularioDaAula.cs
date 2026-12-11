using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FormularioDaAula : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AulaFormularios",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AulaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotaMaxima = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaFormularios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaFormularios_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalSchema: "ESCOLA",
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AulaFormularioPerguntas",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FormularioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Enunciado = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    RespostaEsperada = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaFormularioPerguntas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaFormularioPerguntas_AulaFormularios_FormularioId",
                        column: x => x.FormularioId,
                        principalSchema: "ESCOLA",
                        principalTable: "AulaFormularios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AulaFormularioRespostas",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FormularioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nota = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    LancadaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RespondidaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaFormularioRespostas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaFormularioRespostas_AulaFormularios_FormularioId",
                        column: x => x.FormularioId,
                        principalSchema: "ESCOLA",
                        principalTable: "AulaFormularios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AulaFormularioRespostas_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AulaFormularioOpcoes",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PerguntaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Correta = table.Column<bool>(type: "bit", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaFormularioOpcoes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaFormularioOpcoes_AulaFormularioPerguntas_PerguntaId",
                        column: x => x.PerguntaId,
                        principalSchema: "ESCOLA",
                        principalTable: "AulaFormularioPerguntas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AulaFormularioRespostasItens",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RespostaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PerguntaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValorTexto = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ValorNumero = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    OpcaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaFormularioRespostasItens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaFormularioRespostasItens_AulaFormularioRespostas_RespostaId",
                        column: x => x.RespostaId,
                        principalSchema: "ESCOLA",
                        principalTable: "AulaFormularioRespostas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AulaFormularioOpcoes_PerguntaId",
                schema: "ESCOLA",
                table: "AulaFormularioOpcoes",
                column: "PerguntaId");

            migrationBuilder.CreateIndex(
                name: "IX_AulaFormularioPerguntas_FormularioId",
                schema: "ESCOLA",
                table: "AulaFormularioPerguntas",
                column: "FormularioId");

            migrationBuilder.CreateIndex(
                name: "IX_AulaFormularioRespostas_AlunoId",
                schema: "ESCOLA",
                table: "AulaFormularioRespostas",
                column: "AlunoId");

            migrationBuilder.CreateIndex(
                name: "IX_AulaFormularioRespostas_FormularioId_AlunoId",
                schema: "ESCOLA",
                table: "AulaFormularioRespostas",
                columns: new[] { "FormularioId", "AlunoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AulaFormularioRespostasItens_RespostaId_PerguntaId",
                schema: "ESCOLA",
                table: "AulaFormularioRespostasItens",
                columns: new[] { "RespostaId", "PerguntaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AulaFormularios_AulaId",
                schema: "ESCOLA",
                table: "AulaFormularios",
                column: "AulaId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AulaFormularioOpcoes",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaFormularioRespostasItens",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaFormularioPerguntas",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaFormularioRespostas",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaFormularios",
                schema: "ESCOLA");
        }
    }
}
