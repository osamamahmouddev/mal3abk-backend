using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Venues.Infrastructure.Migrations;

public partial class GenericFeaturedAds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "VenueId",
            schema: "venues",
            table: "featured_placements",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<string>(
            name: "ImageUrl",
            schema: "venues",
            table: "featured_placements",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM venues.featured_placements WHERE \"VenueId\" IS NULL;");
        migrationBuilder.DropColumn(
            name: "ImageUrl",
            schema: "venues",
            table: "featured_placements");

        migrationBuilder.AlterColumn<Guid>(
            name: "VenueId",
            schema: "venues",
            table: "featured_placements",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }
}
