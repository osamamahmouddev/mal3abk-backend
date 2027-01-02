using Malabak.Modules.Notifications.Domain.Campaigns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Notifications.Infrastructure.Configurations;

public sealed class CampaignConfiguration : IEntityTypeConfiguration<NotificationCampaign>, IEntityTypeConfiguration<CampaignMessage>, IEntityTypeConfiguration<CampaignRun>, IEntityTypeConfiguration<CampaignDailyReservation>
{
    public void Configure(EntityTypeBuilder<NotificationCampaign> b)
    {
        b.ToTable("campaigns"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(100); b.Property(x => x.RowVersion).IsRowVersion(); b.Property(x => x.Version).IsConcurrencyToken();
        b.HasIndex(x => new { x.Enabled, x.NextDueAtUtc });
        b.HasMany(x => x.Messages).WithOne().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
    public void Configure(EntityTypeBuilder<CampaignMessage> b)
    {
        b.ToTable("campaign_messages"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TitleAr).HasMaxLength(120); b.Property(x => x.TitleEn).HasMaxLength(120);
        b.Property(x => x.BodyAr).HasMaxLength(1000); b.Property(x => x.BodyEn).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
    public void Configure(EntityTypeBuilder<CampaignRun> b)
    {
        b.ToTable("campaign_runs"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Version).IsConcurrencyToken(); b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.TitleAr).HasMaxLength(120); b.Property(x => x.TitleEn).HasMaxLength(120);
        b.Property(x => x.BodyAr).HasMaxLength(1000); b.Property(x => x.BodyEn).HasMaxLength(1000);
        b.HasIndex(x => new { x.CampaignId, x.ScheduledAtUtc }).IsUnique().HasFilter("\"Manual\" = FALSE");
        b.HasIndex(x => new { x.CompletedAtUtc, x.CreatedAtUtc });
    }
    public void Configure(EntityTypeBuilder<CampaignDailyReservation> b)
    {
        b.ToTable("campaign_daily_reservations"); b.HasKey(x => new { x.UserId, x.CairoDay });
    }
}
