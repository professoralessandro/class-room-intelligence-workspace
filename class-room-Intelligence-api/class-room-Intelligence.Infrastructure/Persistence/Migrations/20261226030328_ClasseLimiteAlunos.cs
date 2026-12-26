using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClasseLimiteAlunos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "QuantidadeMaximaAlunos",
                schema: "ESCOLA",
                table: "Classes",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuantidadeMaximaAlunos",
                schema: "ESCOLA",
                table: "Classes");
        }
    }
}
