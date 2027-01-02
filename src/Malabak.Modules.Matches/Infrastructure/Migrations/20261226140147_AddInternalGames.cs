using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Matches.Infrastructure.Migrations;
/// <inheritdoc />
public partial class AddInternalGames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "internal_games",
            schema: "matches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedByPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Location = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ResponseDeadlineUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                PlayersPerSide = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ReminderSentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_internal_games", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "internal_game_participants",
            schema: "matches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InternalGameId = table.Column<Guid>(type: "uuid", nullable: false),
                PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                Attendance = table.Column<int>(type: "integer", nullable: true),
                Side = table.Column<int>(type: "integer", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_internal_game_participants", x => x.Id);
                table.ForeignKey(
                    name: "FK_internal_game_participants_internal_games_InternalGameId",
                    column: x => x.InternalGameId,
                    principalSchema: "matches",
                    principalTable: "internal_games",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_internal_game_participants_InternalGameId_PlayerId",
            schema: "matches",
            table: "internal_game_participants",
            columns: new[] { "InternalGameId", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_internal_game_participants_PlayerId",
            schema: "matches",
            table: "internal_game_participants",
            column: "PlayerId");

        migrationBuilder.CreateIndex(
            name: "IX_internal_games_CreatedByPlayerId",
            schema: "matches",
            table: "internal_games",
            column: "CreatedByPlayerId");

        migrationBuilder.CreateIndex(
            name: "IX_internal_games_Status_ResponseDeadlineUtc",
            schema: "matches",
            table: "internal_games",
            columns: new[] { "Status", "ResponseDeadlineUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_internal_games_TeamId_StartsAtUtc",
            schema: "matches",
            table: "internal_games",
            columns: new[] { "TeamId", "StartsAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "internal_game_participants",
            schema: "matches");

        migrationBuilder.DropTable(
            name: "internal_games",
            schema: "matches");
    }
}
