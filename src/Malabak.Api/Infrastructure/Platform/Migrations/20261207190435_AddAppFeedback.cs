using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Api.Infrastructure.Platform.Migrations;

/// <inheritdoc />
public partial class AddAppFeedback : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "app_feedback",
            schema: "platform",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Rating = table.Column<int>(type: "integer", nullable: false),
                Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Platform = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                AppVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_app_feedback", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_app_feedback_CreatedAtUtc",
            schema: "platform",
            table: "app_feedback",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_app_feedback_UserId",
            schema: "platform",
            table: "app_feedback",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "app_feedback",
            schema: "platform");
    }
}
