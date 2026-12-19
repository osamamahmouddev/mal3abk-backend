using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Malabak.Modules.Teams.Infrastructure;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

[DbContext(typeof(TeamsDbContext))]
[Migration("20261219100000_AddChallengeLinkedFairPlayReports")]
public partial class AddChallengeLinkedFairPlayReports : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ChallengeId",
            schema: "teams",
            table: "fair_play_reports",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_fair_play_reports_ChallengeId_ReporterTeamId",
            schema: "teams",
            table: "fair_play_reports",
            columns: new[] { "ChallengeId", "ReporterTeamId" },
            unique: true,
            filter: "\"ChallengeId\" IS NOT NULL AND \"Category\" = 6 AND \"IsDeleted\" = FALSE");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_fair_play_reports_ChallengeId_ReporterTeamId",
            schema: "teams",
            table: "fair_play_reports");

        migrationBuilder.DropColumn(
            name: "ChallengeId",
            schema: "teams",
            table: "fair_play_reports");
    }
}
