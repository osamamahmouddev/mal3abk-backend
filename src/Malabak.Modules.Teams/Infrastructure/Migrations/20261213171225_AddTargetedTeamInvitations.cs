using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

    /// <inheritdoc />
    public partial class AddTargetedTeamInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "team_invitations",
                schema: "teams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    InviterPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitedPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    InviteCode = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ResolvedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_invitations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_team_invitations_InvitedPlayerId_Status",
                schema: "teams",
                table: "team_invitations",
                columns: new[] { "InvitedPlayerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_team_invitations_TeamId_Status",
                schema: "teams",
                table: "team_invitations",
                columns: new[] { "TeamId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_team_invitations_one_pending_player",
                schema: "teams",
                table: "team_invitations",
                columns: new[] { "TeamId", "InvitedPlayerId" },
                unique: true,
                filter: "\"Status\" = 1 AND NOT \"IsDeleted\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "team_invitations",
                schema: "teams");
        }
    }
