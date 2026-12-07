using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Matches.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddExternalVenues : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "ProposedVenueLatitude",
            schema: "matches",
            table: "team_challenges",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "ProposedVenueLongitude",
            schema: "matches",
            table: "team_challenges",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProposedVenuePhone",
            schema: "matches",
            table: "team_challenges",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "VenueBookedAtUtc",
            schema: "matches",
            table: "matches",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "VenueBookedByPlayerId",
            schema: "matches",
            table: "matches",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "VenueBookedByTeamId",
            schema: "matches",
            table: "matches",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "VenueBookingStatus",
            schema: "matches",
            table: "matches",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<double>(
            name: "VenueLatitude",
            schema: "matches",
            table: "matches",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "VenueLongitude",
            schema: "matches",
            table: "matches",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "VenuePhone",
            schema: "matches",
            table: "matches",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ProposedVenueLatitude",
            schema: "matches",
            table: "team_challenges");

        migrationBuilder.DropColumn(
            name: "ProposedVenueLongitude",
            schema: "matches",
            table: "team_challenges");

        migrationBuilder.DropColumn(
            name: "ProposedVenuePhone",
            schema: "matches",
            table: "team_challenges");

        migrationBuilder.DropColumn(
            name: "VenueBookedAtUtc",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "VenueBookedByPlayerId",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "VenueBookedByTeamId",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "VenueBookingStatus",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "VenueLatitude",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "VenueLongitude",
            schema: "matches",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "VenuePhone",
            schema: "matches",
            table: "matches");
    }
}
