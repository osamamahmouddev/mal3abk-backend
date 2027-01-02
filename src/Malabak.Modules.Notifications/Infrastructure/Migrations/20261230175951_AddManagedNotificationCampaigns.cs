using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Malabak.Modules.Notifications.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddManagedNotificationCampaigns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "CampaignRunId",
            schema: "notifications",
            table: "outbox",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CampaignRunId",
            schema: "notifications",
            table: "notifications",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "InAppVisible",
            schema: "notifications",
            table: "notifications",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.CreateTable(
            name: "campaign_daily_reservations",
            schema: "notifications",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                CairoDay = table.Column<DateOnly>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_campaign_daily_reservations", x => new { x.UserId, x.CairoDay });
            });

        migrationBuilder.CreateTable(
            name: "campaign_runs",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                ScheduledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Manual = table.Column<bool>(type: "boolean", nullable: false),
                Generation = table.Column<long>(type: "bigint", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                TitleAr = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                BodyAr = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                TitleEn = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                BodyEn = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Destination = table.Column<int>(type: "integer", nullable: false),
                Cursor = table.Column<Guid>(type: "uuid", nullable: true),
                Queued = table.Column<int>(type: "integer", nullable: false),
                Skipped = table.Column<int>(type: "integer", nullable: false),
                CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Cancelled = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_campaign_runs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "campaigns",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Frequency = table.Column<int>(type: "integer", nullable: false),
                MinuteOfDay = table.Column<int>(type: "integer", nullable: false),
                WeekDay = table.Column<int>(type: "integer", nullable: false),
                OnceAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                NextDueAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                StopGeneration = table.Column<long>(type: "bigint", nullable: false),
                MessageSequence = table.Column<long>(type: "bigint", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_campaigns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "campaign_messages",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                TitleAr = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                BodyAr = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                TitleEn = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                BodyEn = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Destination = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_campaign_messages", x => x.Id);
                table.ForeignKey(
                    name: "FK_campaign_messages_campaigns_CampaignId",
                    column: x => x.CampaignId,
                    principalSchema: "notifications",
                    principalTable: "campaigns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_outbox_CampaignRunId",
            schema: "notifications",
            table: "outbox",
            column: "CampaignRunId");

        migrationBuilder.CreateIndex(
            name: "IX_notifications_CampaignRunId",
            schema: "notifications",
            table: "notifications",
            column: "CampaignRunId");

        migrationBuilder.CreateIndex(
            name: "IX_campaign_messages_CampaignId",
            schema: "notifications",
            table: "campaign_messages",
            column: "CampaignId");

        migrationBuilder.CreateIndex(
            name: "IX_campaign_runs_CampaignId_ScheduledAtUtc",
            schema: "notifications",
            table: "campaign_runs",
            columns: new[] { "CampaignId", "ScheduledAtUtc" },
            unique: true,
            filter: "\"Manual\" = FALSE");

        migrationBuilder.CreateIndex(
            name: "IX_campaign_runs_CompletedAtUtc_CreatedAtUtc",
            schema: "notifications",
            table: "campaign_runs",
            columns: new[] { "CompletedAtUtc", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_campaigns_Enabled_NextDueAtUtc",
            schema: "notifications",
            table: "campaigns",
            columns: new[] { "Enabled", "NextDueAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "campaign_daily_reservations",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "campaign_messages",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "campaign_runs",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "campaigns",
            schema: "notifications");

        migrationBuilder.DropIndex(
            name: "IX_outbox_CampaignRunId",
            schema: "notifications",
            table: "outbox");

        migrationBuilder.DropIndex(
            name: "IX_notifications_CampaignRunId",
            schema: "notifications",
            table: "notifications");

        migrationBuilder.DropColumn(
            name: "CampaignRunId",
            schema: "notifications",
            table: "outbox");

        migrationBuilder.DropColumn(
            name: "CampaignRunId",
            schema: "notifications",
            table: "notifications");

        migrationBuilder.DropColumn(
            name: "InAppVisible",
            schema: "notifications",
            table: "notifications");
    }
}
