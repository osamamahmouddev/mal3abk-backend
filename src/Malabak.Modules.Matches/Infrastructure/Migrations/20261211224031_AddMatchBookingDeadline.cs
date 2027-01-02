using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Matches.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddMatchBookingDeadline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "BookingReminderSentAtUtc",
            schema: "matches",
            table: "matches",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "CancellationKind",
            schema: "matches",
            table: "matches",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "SlotTakenAtUtc",
            schema: "matches",
            table: "matches",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BookingReminderSentAtUtc",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "CancellationKind",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "SlotTakenAtUtc",
            schema: "matches",
            table: "matches");
    }
}
