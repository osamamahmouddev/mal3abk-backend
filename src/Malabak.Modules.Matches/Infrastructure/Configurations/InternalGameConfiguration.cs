using Malabak.Modules.Matches.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Matches.Infrastructure.Configurations;

public sealed class InternalGameConfiguration : IEntityTypeConfiguration<InternalGame>
{
    public void Configure(EntityTypeBuilder<InternalGame> builder)
    {
        builder.ToTable("internal_games");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Location).HasMaxLength(250);
        builder.Property(x => x.CancellationReason).HasMaxLength(500);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.TeamId, x.StartsAtUtc });
        builder.HasIndex(x => x.CreatedByPlayerId);
        builder.HasIndex(x => new { x.Status, x.ResponseDeadlineUtc });
        builder.HasMany(x => x.Participants).WithOne().HasForeignKey(x => x.InternalGameId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Participants).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
