using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Api.Infrastructure.Media.Migrations;

/// <inheritdoc />
public partial class AddMediaAssetExpiration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ExpiresAtUtc",
            schema: "media",
            table: "assets",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_assets_Purpose_ExpiresAtUtc",
            schema: "media",
            table: "assets",
            columns: new[] { "Purpose", "ExpiresAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_assets_Purpose_ExpiresAtUtc",
            schema: "media",
            table: "assets");

        migrationBuilder.DropColumn(
            name: "ExpiresAtUtc",
            schema: "media",
            table: "assets");
    }
}
