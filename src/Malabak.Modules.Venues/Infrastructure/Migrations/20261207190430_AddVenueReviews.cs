using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Venues.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddVenueReviews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "venue_reviews",
            schema: "venues",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VenueId = table.Column<Guid>(type: "uuid", nullable: false),
                BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                Rating = table.Column<int>(type: "integer", nullable: false),
                Tags = table.Column<List<string>>(type: "text[]", nullable: false),
                Comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                RejectionReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                ModeratedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ModeratedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OwnerReply = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                OwnerReplyByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                OwnerRepliedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                PlayedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_venue_reviews", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_venue_reviews_BookingId",
            schema: "venues",
            table: "venue_reviews",
            column: "BookingId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_venue_reviews_PlayerId",
            schema: "venues",
            table: "venue_reviews",
            column: "PlayerId");

        migrationBuilder.CreateIndex(
            name: "IX_venue_reviews_Status_CreatedAtUtc",
            schema: "venues",
            table: "venue_reviews",
            columns: new[] { "Status", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_venue_reviews_VenueId_Status_CreatedAtUtc",
            schema: "venues",
            table: "venue_reviews",
            columns: new[] { "VenueId", "Status", "CreatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "venue_reviews",
            schema: "venues");
    }
}
