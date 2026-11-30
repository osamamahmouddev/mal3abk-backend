using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Api.Infrastructure.Platform.Migrations;

/// <summary>Anonymous landing page analytics events (no personal data), kept 180 days.</summary>
public partial class LandingEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "landing_events",
            schema: "platform",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SessionId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Target = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                Value = table.Column<int>(type: "integer", nullable: true),
                Device = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                ReferrerHost = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                UtmSource = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                UtmCampaign = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_landing_events", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_landing_events_CreatedAtUtc",
            schema: "platform",
            table: "landing_events",
            column: "CreatedAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "landing_events",
            schema: "platform");
    }
}
