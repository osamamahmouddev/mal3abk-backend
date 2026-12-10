using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatReportConfiguration : IEntityTypeConfiguration<ChatReport>
{
    public void Configure(EntityTypeBuilder<ChatReport> builder)
    {
        builder.ToTable("chat_reports");
        builder.HasKey(report => report.Id);
        builder.Property(report => report.Reason).HasMaxLength(500).IsRequired();
        builder.Property(report => report.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(report => new { report.Status, report.CreatedAtUtc });
        builder.HasIndex(report => new { report.MessageId, report.ReporterUserId }).IsUnique();
    }
}
