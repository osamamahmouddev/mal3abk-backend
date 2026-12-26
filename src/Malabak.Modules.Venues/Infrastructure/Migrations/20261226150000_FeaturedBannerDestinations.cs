using Malabak.Modules.Venues.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Venues.Infrastructure.Migrations;

[DbContext(typeof(VenuesDbContext))]
[Migration("20261226150000_FeaturedBannerDestinations")]
public sealed class FeaturedBannerDestinations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DestinationType",
            schema: "venues",
            table: "featured_placements",
            type: "character varying(12)",
            maxLength: 12,
            nullable: false,
            defaultValue: "None");

        migrationBuilder.Sql("UPDATE venues.featured_placements SET \"DestinationType\" = 'Venue' WHERE \"VenueId\" IS NOT NULL;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DestinationType",
            schema: "venues",
            table: "featured_placements");
    }
}
