using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Venues.Infrastructure.Migrations;

public partial class DepositNotificationSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "DepositNotificationsEnabled",
            schema: "venues",
            table: "venues",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<int>(
            name: "DepositReminderAfterMinutes",
            schema: "venues",
            table: "venues",
            type: "integer",
            nullable: false,
            defaultValue: 10);

        migrationBuilder.AddColumn<string>(
            name: "DepositWhatsAppRecipients",
            schema: "venues",
            table: "venues",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "DepositNotificationsEnabled", schema: "venues", table: "venues");
        migrationBuilder.DropColumn(name: "DepositReminderAfterMinutes", schema: "venues", table: "venues");
        migrationBuilder.DropColumn(name: "DepositWhatsAppRecipients", schema: "venues", table: "venues");
    }
}
