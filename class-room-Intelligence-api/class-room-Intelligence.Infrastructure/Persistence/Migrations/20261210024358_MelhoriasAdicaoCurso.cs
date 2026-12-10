using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace class_room_Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MelhoriasAdicaoCurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DataFim",
                schema: "ESCOLA",
                table: "Projetos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DataInicio",
                schema: "ESCOLA",
                table: "Projetos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DataEstreia",
                schema: "ESCOLA",
                table: "Aulas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EstreiaImediata",
                schema: "ESCOLA",
                table: "Aulas",
                type: "bit",
                nullable: false,
                // Aulas que ja existiam foram publicadas sem agendamento: entram
                // como estreia imediata. Com false, TODA aula antiga sumiria da
                // lista do aluno (regra nova aplicada retroativamente).
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DataFim",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "DataInicio",
                schema: "ESCOLA",
                table: "Projetos");

            migrationBuilder.DropColumn(
                name: "DataEstreia",
                schema: "ESCOLA",
                table: "Aulas");

            migrationBuilder.DropColumn(
                name: "EstreiaImediata",
                schema: "ESCOLA",
                table: "Aulas");
        }
    }
}
