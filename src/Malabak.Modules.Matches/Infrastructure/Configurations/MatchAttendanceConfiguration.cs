using Malabak.Modules.Matches.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Matches.Infrastructure.Configurations;

public sealed class MatchAttendanceConfiguration : IEntityTypeConfiguration<MatchAttendance>
{
    public void Configure(EntityTypeBuilder<MatchAttendance> builder)
    {
        builder.ToTable("match_attendance");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MatchId).IsRequired();
        builder.Property(x => x.PlayerId).IsRequired();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.HasIndex(x => new { x.MatchId, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.MatchId, x.Status });
    }
}
