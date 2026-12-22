using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DossieVocal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DossieVocais",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjetoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Idade = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    DataAvaliacao = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExperienciaMusical = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EstiloMusical = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DificuldadeRelatada = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ObjetivosVocais = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ClassificacaoVocal = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ClassificacaoVocalOutra = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TimbrePassagem = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Reavaliacao30 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reavaliacao60 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reavaliacao90 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PeriodoAcompanhamento = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PrincipaisAvancos = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    PontosADesenvolver = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    MetasProximoPeriodo = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ObservacoesAdicionais = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AutoSenteFacilidade = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AutoReducaoEsforco = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AutoCansaco = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AutoNotasMaisConforto = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AutoSegurancaRepertorio = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CriadoPorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieVocais", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DossieVocais_Projetos_ProjetoId",
                        column: x => x.ProjetoId,
                        principalSchema: "ESCOLA",
                        principalTable: "Projetos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DossieVocais_Usuarios_AlunoId",
                        column: x => x.AlunoId,
                        principalSchema: "USUARIO",
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DossieVocalConjuntos",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieVocalConjuntos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DossieVocalSecoes",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    SugestoesCsv = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieVocalSecoes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DossieVocalSessoes",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DossieId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Data = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ObjetivoAula = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExerciciosAplicados = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RespostaVocal = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Orientacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieVocalSessoes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DossieVocalSessoes_DossieVocais_DossieId",
                        column: x => x.DossieId,
                        principalSchema: "ESCOLA",
                        principalTable: "DossieVocais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DossieVocalItens",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SecaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SugestoesCsv = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieVocalItens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DossieVocalItens_DossieVocalSecoes_SecaoId",
                        column: x => x.SecaoId,
                        principalSchema: "ESCOLA",
                        principalTable: "DossieVocalSecoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DossieVocalRespostas",
                schema: "ESCOLA",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlunoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SecaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ItemNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ConjuntoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Valor = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AtualizadoPorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DossieVocalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DataCadastro = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DossieVocalRespostas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DossieVocalRespostas_DossieVocais_DossieVocalId",
                        column: x => x.DossieVocalId,
                        principalSchema: "ESCOLA",
                        principalTable: "DossieVocais",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DossieVocalRespostas_DossieVocalConjuntos_ConjuntoId",
                        column: x => x.ConjuntoId,
                        principalSchema: "ESCOLA",
                        principalTable: "DossieVocalConjuntos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DossieVocalRespostas_DossieVocalItens_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "ESCOLA",
                        principalTable: "DossieVocalItens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocais_AlunoId_ProjetoId_Ativo",
                schema: "ESCOLA",
                table: "DossieVocais",
                columns: new[] { "AlunoId", "ProjetoId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocais_ProjetoId_AlunoId",
                schema: "ESCOLA",
                table: "DossieVocais",
                columns: new[] { "ProjetoId", "AlunoId" });

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalConjuntos_Nome",
                schema: "ESCOLA",
                table: "DossieVocalConjuntos",
                column: "Nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalConjuntos_Ordem",
                schema: "ESCOLA",
                table: "DossieVocalConjuntos",
                column: "Ordem");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalItens_SecaoId_Nome",
                schema: "ESCOLA",
                table: "DossieVocalItens",
                columns: new[] { "SecaoId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalRespostas_AlunoId_ConjuntoId_ItemId",
                schema: "ESCOLA",
                table: "DossieVocalRespostas",
                columns: new[] { "AlunoId", "ConjuntoId", "ItemId" },
                unique: true,
                filter: "[ItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalRespostas_AlunoId_ConjuntoId_ItemNome",
                schema: "ESCOLA",
                table: "DossieVocalRespostas",
                columns: new[] { "AlunoId", "ConjuntoId", "ItemNome" });

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalRespostas_ConjuntoId",
                schema: "ESCOLA",
                table: "DossieVocalRespostas",
                column: "ConjuntoId");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalRespostas_DossieVocalId",
                schema: "ESCOLA",
                table: "DossieVocalRespostas",
                column: "DossieVocalId");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalRespostas_ItemId",
                schema: "ESCOLA",
                table: "DossieVocalRespostas",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalSecoes_Nome",
                schema: "ESCOLA",
                table: "DossieVocalSecoes",
                column: "Nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalSecoes_Ordem",
                schema: "ESCOLA",
                table: "DossieVocalSecoes",
                column: "Ordem");

            migrationBuilder.CreateIndex(
                name: "IX_DossieVocalSessoes_DossieId_Ordem",
                schema: "ESCOLA",
                table: "DossieVocalSessoes",
                columns: new[] { "DossieId", "Ordem" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DossieVocalRespostas",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "DossieVocalSessoes",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "DossieVocalConjuntos",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "DossieVocalItens",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "DossieVocais",
                schema: "ESCOLA");

            migrationBuilder.DropTable(
                name: "DossieVocalSecoes",
                schema: "ESCOLA");
        }
    }
}
