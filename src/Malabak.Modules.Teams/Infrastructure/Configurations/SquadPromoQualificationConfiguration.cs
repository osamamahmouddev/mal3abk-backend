using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class SquadPromoQualificationConfiguration : IEntityTypeConfiguration<SquadPromoQualification>
{
    public void Configure(EntityTypeBuilder<SquadPromoQualification> builder)
    {
        builder.ToTable("squad_promo_qualifications");
        builder.HasKey(qualification => qualification.Id);
        builder.HasIndex(qualification => qualification.TeamId)
            .IsUnique()
            .HasDatabaseName("UX_squad_promo_qualifications_team");
        builder.Property(qualification => qualification.QualifyingMemberCount).IsRequired();
        builder.Property(qualification => qualification.QualifiedAtUtc).IsRequired();
    }
}
