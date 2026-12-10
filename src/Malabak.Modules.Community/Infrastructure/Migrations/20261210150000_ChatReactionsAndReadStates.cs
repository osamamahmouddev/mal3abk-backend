using Malabak.Modules.Community.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Community.Infrastructure.Migrations;

[DbContext(typeof(CommunityDbContext))]
[Migration("20261210150000_ChatReactionsAndReadStates")]
public partial class ChatReactionsAndReadStates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "chat_message_reactions",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Reaction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_chat_message_reactions", x => x.Id));

        migrationBuilder.CreateTable(
            name: "chat_room_read_states",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LastReadAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_chat_room_read_states", x => x.Id));

        migrationBuilder.CreateIndex("IX_chat_message_reactions_MessageId", "chat_message_reactions", "MessageId", "community");
        migrationBuilder.CreateIndex("IX_chat_message_reactions_MessageId_UserId", "chat_message_reactions", new[] { "MessageId", "UserId" }, "community", unique: true);
        migrationBuilder.CreateIndex("IX_chat_room_read_states_RoomId_UserId", "chat_room_read_states", new[] { "RoomId", "UserId" }, "community", unique: true);
        migrationBuilder.CreateIndex("IX_chat_room_read_states_UserId_LastReadAtUtc", "chat_room_read_states", new[] { "UserId", "LastReadAtUtc" }, "community");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("chat_message_reactions", "community");
        migrationBuilder.DropTable("chat_room_read_states", "community");
    }
}
