using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddTeamStoriesAndTeamFollows : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "team_follows",
            schema: "teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceTeamId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetTeamId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_team_follows", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "team_stories",
            schema: "teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                MediaId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedByPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_team_stories", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_team_follows_SourceTeamId_TargetTeamId",
            schema: "teams",
            table: "team_follows",
            columns: new[] { "SourceTeamId", "TargetTeamId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_team_follows_TargetTeamId_CreatedAtUtc",
            schema: "teams",
            table: "team_follows",
            columns: new[] { "TargetTeamId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_team_stories_MediaId",
            schema: "teams",
            table: "team_stories",
            column: "MediaId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_team_stories_TeamId_ExpiresAtUtc",
            schema: "teams",
            table: "team_stories",
            columns: new[] { "TeamId", "ExpiresAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "team_follows",
            schema: "teams");

        migrationBuilder.DropTable(
            name: "team_stories",
            schema: "teams");
    }
}
