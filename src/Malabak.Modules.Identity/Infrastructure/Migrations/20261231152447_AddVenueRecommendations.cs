using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Identity.Infrastructure.Migrations;

    /// <inheritdoc />
    public partial class AddVenueRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "venue_recommendations",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VenueName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    OwnerNameEncrypted = table.Column<byte[]>(type: "bytea", nullable: true),
                    PhoneEncrypted = table.Column<byte[]>(type: "bytea", nullable: false),
                    LocationDescription = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    LocationUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_venue_recommendations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_venue_recommendations_CreatedAtUtc",
                schema: "identity",
                table: "venue_recommendations",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_venue_recommendations_Status",
                schema: "identity",
                table: "venue_recommendations",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "venue_recommendations",
                schema: "identity");
        }
    }
