using Malabak.Modules.Teams.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

[DbContext(typeof(TeamsDbContext))]
[Migration("20261218120000_AddTeamColor")]
public sealed class AddTeamColor : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TeamColor",
            schema: "teams",
            table: "teams",
            type: "character varying(7)",
            maxLength: 7,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TeamColor",
            schema: "teams",
            table: "teams");
    }
}
