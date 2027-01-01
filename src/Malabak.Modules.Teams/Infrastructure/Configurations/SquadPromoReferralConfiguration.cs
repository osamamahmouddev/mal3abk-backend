using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class SquadPromoReferralConfiguration : IEntityTypeConfiguration<SquadPromoReferral>
{
    public void Configure(EntityTypeBuilder<SquadPromoReferral> builder)
    {
        builder.ToTable("squad_promo_referrals");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ReferredPlayerId)
            .IsUnique()
            .HasDatabaseName("UX_squad_promo_referrals_referred_player");
        builder.HasIndex(x => new { x.TeamId, x.CreatedAtUtc });
        builder.HasIndex(x => x.InviteId);
    }
}
