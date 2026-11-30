using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Api.Infrastructure.Platform.Migrations;

/// <summary>Meta (ads) server events sent from the platform, kept 30 days for the admin page; no personal data.</summary>
public partial class MetaEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "meta_events",
            schema: "platform",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EventName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                EventId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Error = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                IsTest = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_meta_events", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_meta_events_CreatedAtUtc",
            schema: "platform",
            table: "meta_events",
            column: "CreatedAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "meta_events",
            schema: "platform");
    }
}
