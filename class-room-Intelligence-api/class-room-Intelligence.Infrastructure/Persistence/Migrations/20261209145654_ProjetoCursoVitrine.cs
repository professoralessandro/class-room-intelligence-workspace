using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProjetoCursoVitrine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Cor",
                schema: "ESCOLA",
                table: "Projetos",
                type: "nvarchar(9)",
                maxLength: 9,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagemCapaFileId",
                schema: "ESCOLA",
                table: "Projetos",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Preco",
                schema: "ESCOLA",
                table: "Projetos",
                type: "decimal(10,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Cor",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "ImagemCapaFileId",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "Preco",
                schema: "ESCOLA",
                table: "Projetos");
        }
    }
}
