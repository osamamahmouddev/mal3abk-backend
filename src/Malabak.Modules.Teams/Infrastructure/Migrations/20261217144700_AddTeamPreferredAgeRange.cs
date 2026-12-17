using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddTeamPreferredAgeRange : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MaxPreferredAge",
            schema: "teams",
            table: "teams",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MinPreferredAge",
            schema: "teams",
            table: "teams",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MaxPreferredAge",
            schema: "teams",
            table: "teams");

        migrationBuilder.DropColumn(
            name: "MinPreferredAge",
            schema: "teams",
            table: "teams");
    }
}
