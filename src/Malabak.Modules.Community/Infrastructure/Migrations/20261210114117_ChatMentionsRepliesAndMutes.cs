using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Community.Infrastructure.Migrations;
    /// <inheritdoc />
    public partial class ChatMentionsRepliesAndMutes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReplyToMessageId",
                schema: "community",
                table: "chat_messages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "chat_message_mentions",
                schema: "community",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_message_mentions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "chat_mutes",
                schema: "community",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    MutedUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_mutes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_chat_message_mentions_MessageId_TargetId_Type",
                schema: "community",
                table: "chat_message_mentions",
                columns: new[] { "MessageId", "TargetId", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_chat_message_mentions_TargetId",
                schema: "community",
                table: "chat_message_mentions",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_chat_mutes_RoomId_UserId",
                schema: "community",
                table: "chat_mutes",
                columns: new[] { "RoomId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chat_message_mentions",
                schema: "community");

            migrationBuilder.DropTable(
                name: "chat_mutes",
                schema: "community");

            migrationBuilder.DropColumn(
                name: "ReplyToMessageId",
                schema: "community",
                table: "chat_messages");
        }
    }
