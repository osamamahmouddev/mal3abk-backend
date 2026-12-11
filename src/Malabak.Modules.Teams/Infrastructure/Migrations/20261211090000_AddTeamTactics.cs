using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

public partial class AddTeamTactics : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TacticsFormationName",
            schema: "teams",
            table: "teams",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TacticsPlayersPerSide",
            schema: "teams",
            table: "teams",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TacticsSlotsJson",
            schema: "teams",
            table: "teams",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "TacticsUpdatedAtUtc",
            schema: "teams",
            table: "teams",
            type: "timestamp with time zone",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "TacticsFormationName", schema: "teams", table: "teams");
        migrationBuilder.DropColumn(name: "TacticsPlayersPerSide", schema: "teams", table: "teams");
        migrationBuilder.DropColumn(name: "TacticsSlotsJson", schema: "teams", table: "teams");
        migrationBuilder.DropColumn(name: "TacticsUpdatedAtUtc", schema: "teams", table: "teams");
    }
}
