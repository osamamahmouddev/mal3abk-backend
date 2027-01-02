using Malabak.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Notifications.Infrastructure;

public sealed class NotificationsDbContext : DbContext
{
    public const string Schema = NotificationsModule.Schema;

    public DbSet<Domain.Campaigns.NotificationCampaign> Campaigns => Set<Domain.Campaigns.NotificationCampaign>();
    public DbSet<Domain.Campaigns.CampaignRun> CampaignRuns => Set<Domain.Campaigns.CampaignRun>();
    public DbSet<Domain.Campaigns.CampaignDailyReservation> CampaignReservations => Set<Domain.Campaigns.CampaignDailyReservation>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationPreference> Preferences => Set<NotificationPreference>();
    public DbSet<NotificationOutboxMessage> Outbox => Set<NotificationOutboxMessage>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<PushDelivery> PushDeliveries => Set<PushDelivery>();

    public NotificationsDbContext(DbContextOptions<NotificationsDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationsDbContext).Assembly);

        modelBuilder.Entity<Notification>(b =>
        {
            b.ToTable("notifications");
            b.HasKey(n => n.Id);
            b.Property(n => n.Type).HasMaxLength(60).IsRequired();
            b.Property(n => n.Category).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(n => n.DataJson).IsRequired();
            b.Property(n => n.DeepLink).HasMaxLength(300);
            b.Property(n => n.DedupeKey).HasMaxLength(200).IsRequired();
            b.Property(n => n.RowVersion).IsRowVersion();
            b.Property(n => n.InAppVisible).HasDefaultValue(true).ValueGeneratedNever();
            b.HasIndex(n => n.CampaignRunId);
            b.Ignore(n => n.Data);
            b.HasIndex(n => new { n.UserId, n.DedupeKey }).IsUnique();
            b.HasIndex(n => new { n.UserId, n.CreatedAtUtc });
            b.HasIndex(n => new { n.UserId, n.ReadAtUtc });
        });

        modelBuilder.Entity<NotificationPreference>(b =>
        {
            b.ToTable("preferences");
            b.HasKey(p => new { p.UserId, p.Category });
            b.Property(p => p.Category).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<NotificationOutboxMessage>(b =>
        {
            b.ToTable("outbox");
            b.HasKey(m => m.Id);
            b.Property(m => m.Type).HasMaxLength(60).IsRequired();
            b.Property(m => m.DataJson).IsRequired();
            b.Property(m => m.DedupeKey).HasMaxLength(200).IsRequired();
            b.Property(m => m.Error).HasMaxLength(500);
            b.HasIndex(m => m.CampaignRunId);
            b.Ignore(m => m.Data);
            b.HasIndex(m => new { m.ProcessedAtUtc, m.CreatedAtUtc });
        });

        modelBuilder.Entity<DeviceToken>(b =>
        {
            b.ToTable("device_tokens");
            b.HasKey(t => t.Id);
            b.Property(t => t.Token).HasMaxLength(DeviceToken.MaxTokenLength).IsRequired();
            b.Property(t => t.Platform).HasConversion<string>().HasMaxLength(10).IsRequired();
            b.Property(t => t.Language).HasMaxLength(5).IsRequired();
            b.Property(t => t.DeactivatedReason).HasMaxLength(40);
            b.HasIndex(t => t.Token).IsUnique();
            b.HasIndex(t => new { t.UserId, t.IsActive });
            b.HasIndex(t => t.SessionId);
        });

        modelBuilder.Entity<PushDelivery>(b =>
        {
            b.ToTable("push_deliveries");
            b.HasKey(d => d.Id);
            b.Property(d => d.Status).HasConversion<string>().HasMaxLength(10).IsRequired();
            b.Property(d => d.Error).HasMaxLength(300);
            b.HasIndex(d => new { d.NotificationId, d.DeviceTokenId }).IsUnique(); // dedupe per device
            b.HasIndex(d => new { d.Status, d.NextAttemptAtUtc });
        });
    }
}
