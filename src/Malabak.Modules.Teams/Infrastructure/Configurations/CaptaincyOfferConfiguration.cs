using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class CaptaincyOfferConfiguration : IEntityTypeConfiguration<CaptaincyOffer>
{
    public void Configure(EntityTypeBuilder<CaptaincyOffer> builder)
    {
        builder.ToTable("captaincy_offers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TeamId).IsRequired();
        builder.Property(x => x.FromPlayerId).IsRequired();
        builder.Property(x => x.ToPlayerId).IsRequired();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.ExpiresAtUtc).IsRequired();
        builder.HasIndex(x => new { x.TeamId, x.Status })
            .HasDatabaseName("IX_captaincy_offers_team_status");
        builder.HasIndex(x => x.ToPlayerId);
        builder.HasIndex(x => x.TeamId)
            .IsUnique()
            .HasDatabaseName("UX_captaincy_offers_one_pending_team")
            .HasFilter("\"Status\" = 1 AND NOT \"IsDeleted\"");
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
