using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Venues.Infrastructure.Migrations;

/// <summary>
/// Bookings are whole hours on the hour from now on: every venue and pitch rule moves to a one-hour increment, and its
/// shortest and longest durations round up to whole hours (at least one hour, at most twelve).
/// </summary>
public partial class HourlyBookingRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE venues.booking_rules
            SET "MinDurationMinutes" = GREATEST(60, CEIL("MinDurationMinutes" / 60.0)::int * 60),
                "MaxDurationMinutes" = LEAST(720, GREATEST(CEIL("MaxDurationMinutes" / 60.0)::int * 60, GREATEST(60, CEIL("MinDurationMinutes" / 60.0)::int * 60))),
                "IncrementMinutes" = 60
            WHERE "IncrementMinutes" <> 60 OR "MinDurationMinutes" % 60 <> 0 OR "MaxDurationMinutes" % 60 <> 0;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The earlier half-hour settings are not kept; nothing to undo.
    }
}
