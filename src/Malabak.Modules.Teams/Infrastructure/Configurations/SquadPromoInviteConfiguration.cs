using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class SquadPromoInviteConfiguration : IEntityTypeConfiguration<SquadPromoInvite>
{
    public void Configure(EntityTypeBuilder<SquadPromoInvite> builder)
    {
        builder.ToTable("squad_promo_invites");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InviteCode).HasMaxLength(32).IsRequired();
        builder.HasIndex(x => x.InviteCode).IsUnique().HasDatabaseName("UX_squad_promo_invites_code");
        builder.HasIndex(x => new { x.TeamId, x.CreatedAtUtc });
    }
}
