using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ESCOLA");

            migrationBuilder.EnsureSchema(
                name: "USUARIO");

            migrationBuilder.CreateTable(
                name: "LogAuditoria",
                schema: "USUARIO",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UsuarioEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Perfil = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Metodo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Caminho = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    Recurso = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    RecursoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Detalhe = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ip = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogAuditoria", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Projetos",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ProfessorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Projetos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                schema: "USUARIO",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SenhaHash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Perfil = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Telefone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WhatsAppMensagens",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Telefone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    AutorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Situacao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Tentativas = table.Column<int>(type: "int", nullable: false),
                    Erro = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EnviadaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppMensagens", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Classes",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjetoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Ano = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Semestre = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Classes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Classes_Projetos_ProjetoId",
                        column: x => x.ProjetoId,
                        principalSchema: "ESCOLA",
                        principalTable: "Projetos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AlunoComentarios",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Visibilidade = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlunoComentarios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AlunoComentarios_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AlunoComentarios_Usuarios_AutorId",
                        column: x => x.AutorId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Aulas",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClasseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Titulo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Conteudo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DataAula = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aulas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Aulas_Classes_ClasseId",
                        column: x => x.ClasseId,
                        principalSchema: "ESCOLA",
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Matriculas",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClasseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataEntrada = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Situacao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Matriculas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Matriculas_Classes_ClasseId",
                        column: x => x.ClasseId,
                        principalSchema: "ESCOLA",
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Matriculas_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AulaAlunos",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AulaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaAlunos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaAlunos_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalSchema: "ESCOLA",
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AulaAlunos_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AulaComentarios",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AulaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Visibilidade = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaComentarios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaComentarios_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalSchema: "ESCOLA",
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AulaComentarios_Usuarios_AutorId",
                        column: x => x.AutorId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AulaMateriais",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AulaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    ArquivoFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UrlExterna = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Titulo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Descricao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AulaMateriais", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AulaMateriais_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalSchema: "ESCOLA",
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AlunoComentarios_AlunoId_Visibilidade",
                schema: "ESCOLA",
                table: "AlunoComentarios",
                columns: new[] { "AlunoId", "Visibilidade" });

            migrationBuilder.CreateIndex(
                name: "IX_AlunoComentarios_AutorId",
                schema: "ESCOLA",
                table: "AlunoComentarios",
                column: "AutorId");

            migrationBuilder.CreateIndex(
                name: "IX_AulaAlunos_AlunoId",
                schema: "ESCOLA",
                table: "AulaAlunos",
                column: "AlunoId");

            migrationBuilder.CreateIndex(
                name: "IX_AulaAlunos_AulaId_AlunoId",
                schema: "ESCOLA",
                table: "AulaAlunos",
                columns: new[] { "AulaId", "AlunoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AulaComentarios_AulaId_Visibilidade",
                schema: "ESCOLA",
                table: "AulaComentarios",
                columns: new[] { "AulaId", "Visibilidade" });

            migrationBuilder.CreateIndex(
                name: "IX_AulaComentarios_AutorId",
                schema: "ESCOLA",
                table: "AulaComentarios",
                column: "AutorId");

            migrationBuilder.CreateIndex(
                name: "IX_AulaMateriais_AulaId",
                schema: "ESCOLA",
                table: "AulaMateriais",
                column: "AulaId");

            migrationBuilder.CreateIndex(
                name: "IX_Aulas_ClasseId_DataAula",
                schema: "ESCOLA",
                table: "Aulas",
                columns: new[] { "ClasseId", "DataAula" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Classes_ProjetoId_Nome",
                schema: "ESCOLA",
                table: "Classes",
                columns: new[] { "ProjetoId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogAuditoria_DataCadastro",
                schema: "USUARIO",
                table: "LogAuditoria",
                column: "DataCadastro");

            migrationBuilder.CreateIndex(
                name: "IX_LogAuditoria_UsuarioId_DataCadastro",
                schema: "USUARIO",
                table: "LogAuditoria",
                columns: new[] { "UsuarioId", "DataCadastro" });

            migrationBuilder.CreateIndex(
                name: "IX_Matriculas_AlunoId",
                schema: "ESCOLA",
                table: "Matriculas",
                column: "AlunoId");

            migrationBuilder.CreateIndex(
                name: "IX_Matriculas_ClasseId_AlunoId",
                schema: "ESCOLA",
                table: "Matriculas",
                columns: new[] { "ClasseId", "AlunoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Projetos_ProfessorId_Nome",
                schema: "ESCOLA",
                table: "Projetos",
                columns: new[] { "ProfessorId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_Email",
                schema: "USUARIO",
                table: "Usuarios",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppMensagens_Situacao_DataCadastro",
                schema: "ESCOLA",
                table: "WhatsAppMensagens",
                columns: new[] { "Situacao", "DataCadastro" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AlunoComentarios",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaAlunos",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaComentarios",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "AulaMateriais",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "LogAuditoria",
                schema: "USUARIO");

            migrationBuilder.DropTable(
                name: "Matriculas",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "WhatsAppMensagens",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "Aulas",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "Usuarios",
                schema: "USUARIO");

            migrationBuilder.DropTable(
                name: "Classes",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "Projetos",
                schema: "ESCOLA");
        }
    }
}
