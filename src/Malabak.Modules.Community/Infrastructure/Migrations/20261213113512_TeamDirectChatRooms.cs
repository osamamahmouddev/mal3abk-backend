using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Community.Infrastructure.Migrations;

/// <inheritdoc />
public partial class TeamDirectChatRooms : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_chat_rooms_TeamId",
            schema: "community",
            table: "chat_rooms");

        migrationBuilder.AddColumn<Guid>(
            name: "OtherTeamId",
            schema: "community",
            table: "chat_rooms",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_chat_rooms_TeamId",
            schema: "community",
            table: "chat_rooms",
            column: "TeamId",
            unique: true,
            filter: "\"Type\" = 'Team' AND \"TeamId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_chat_rooms_Type_TeamId_OtherTeamId",
            schema: "community",
            table: "chat_rooms",
            columns: new[] { "Type", "TeamId", "OtherTeamId" },
            unique: true,
            filter: "\"Type\" = 'TeamDirect'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_chat_rooms_TeamId",
            schema: "community",
            table: "chat_rooms");

        migrationBuilder.DropIndex(
            name: "IX_chat_rooms_Type_TeamId_OtherTeamId",
            schema: "community",
            table: "chat_rooms");

        migrationBuilder.DropColumn(
            name: "OtherTeamId",
            schema: "community",
            table: "chat_rooms");

        migrationBuilder.CreateIndex(
            name: "IX_chat_rooms_TeamId",
            schema: "community",
            table: "chat_rooms",
            column: "TeamId",
            unique: true,
            filter: "\"TeamId\" IS NOT NULL");
    }
}
