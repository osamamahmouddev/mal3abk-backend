using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Teams.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddSquadPromoReward : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "squad_promo_rewards",
            schema: "teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                QualificationId = table.Column<Guid>(type: "uuid", nullable: false),
                DiscountPercent = table.Column<int>(type: "integer", nullable: false),
                IssuedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ConsumedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                BookingId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_squad_promo_rewards", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_rewards_booking",
            schema: "teams",
            table: "squad_promo_rewards",
            column: "BookingId",
            unique: true,
            filter: "\"BookingId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_rewards_qualification",
            schema: "teams",
            table: "squad_promo_rewards",
            column: "QualificationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_rewards_team",
            schema: "teams",
            table: "squad_promo_rewards",
            column: "TeamId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "squad_promo_rewards",
            schema: "teams");
    }
}
