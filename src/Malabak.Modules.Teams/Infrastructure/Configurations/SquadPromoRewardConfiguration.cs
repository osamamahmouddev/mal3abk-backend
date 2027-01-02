using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class SquadPromoRewardConfiguration : IEntityTypeConfiguration<SquadPromoReward>
{
    public void Configure(EntityTypeBuilder<SquadPromoReward> builder)
    {
        builder.ToTable("squad_promo_rewards");
        builder.HasKey(reward => reward.Id);
        builder.HasIndex(reward => reward.TeamId)
            .IsUnique()
            .HasDatabaseName("UX_squad_promo_rewards_team");
        builder.HasIndex(reward => reward.QualificationId)
            .IsUnique()
            .HasDatabaseName("UX_squad_promo_rewards_qualification");
        builder.HasIndex(reward => reward.BookingId)
            .IsUnique()
            .HasFilter("\"BookingId\" IS NOT NULL")
            .HasDatabaseName("UX_squad_promo_rewards_booking");
        builder.Property(reward => reward.DiscountPercent).IsRequired();
        builder.Property(reward => reward.IssuedAtUtc).IsRequired();
    }
}
