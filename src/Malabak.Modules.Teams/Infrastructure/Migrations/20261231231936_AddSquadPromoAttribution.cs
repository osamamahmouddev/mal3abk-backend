using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddSquadPromoAttribution : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "squad_promo_invites",
            schema: "teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedByPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                InviteCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_squad_promo_invites", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "squad_promo_referrals",
            schema: "teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                InviteId = table.Column<Guid>(type: "uuid", nullable: false),
                ReferredPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_squad_promo_referrals", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_squad_promo_invites_TeamId_CreatedAtUtc",
            schema: "teams",
            table: "squad_promo_invites",
            columns: new[] { "TeamId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_invites_code",
            schema: "teams",
            table: "squad_promo_invites",
            column: "InviteCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_squad_promo_referrals_InviteId",
            schema: "teams",
            table: "squad_promo_referrals",
            column: "InviteId");

        migrationBuilder.CreateIndex(
            name: "IX_squad_promo_referrals_TeamId_CreatedAtUtc",
            schema: "teams",
            table: "squad_promo_referrals",
            columns: new[] { "TeamId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_referrals_referred_player",
            schema: "teams",
            table: "squad_promo_referrals",
            column: "ReferredPlayerId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "squad_promo_invites",
            schema: "teams");

        migrationBuilder.DropTable(
            name: "squad_promo_referrals",
            schema: "teams");
    }
}
