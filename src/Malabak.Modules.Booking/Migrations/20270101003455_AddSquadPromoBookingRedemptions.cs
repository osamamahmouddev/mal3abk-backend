using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Booking.Migrations;

/// <inheritdoc />
public partial class AddSquadPromoBookingRedemptions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "platform_promo_subsidy_amount",
            schema: "booking",
            table: "bookings",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "platform_promo_subsidy_currency",
            schema: "booking",
            table: "bookings",
            type: "character varying(3)",
            maxLength: 3,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "squad_promo_booking_redemptions",
            schema: "booking",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                RedeemedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_squad_promo_booking_redemptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_squad_promo_booking_redemptions_bookings_BookingId",
                    column: x => x.BookingId,
                    principalSchema: "booking",
                    principalTable: "bookings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_booking_redemptions_booking",
            schema: "booking",
            table: "squad_promo_booking_redemptions",
            column: "BookingId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_squad_promo_booking_redemptions_team",
            schema: "booking",
            table: "squad_promo_booking_redemptions",
            column: "TeamId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "squad_promo_booking_redemptions",
            schema: "booking");

        migrationBuilder.DropColumn(
            name: "platform_promo_subsidy_amount",
            schema: "booking",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "platform_promo_subsidy_currency",
            schema: "booking",
            table: "bookings");
    }
}
