using Malabak.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Identity.Infrastructure.Configurations;

public sealed class VenueRecommendationConfiguration : IEntityTypeConfiguration<VenueRecommendation>
{
    public void Configure(EntityTypeBuilder<VenueRecommendation> builder)
    {
        builder.ToTable("venue_recommendations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.VenueName).HasMaxLength(VenueRecommendation.MaxVenueNameLength).IsRequired();
        builder.Property(r => r.OwnerNameEncrypted);
        builder.Property(r => r.PhoneEncrypted).IsRequired();
        builder.Property(r => r.LocationDescription).HasMaxLength(VenueRecommendation.MaxLocationDescriptionLength);
        builder.Property(r => r.LocationUrl).HasMaxLength(VenueRecommendation.MaxLocationUrlLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(r => r.CreatedAtUtc);
        builder.HasIndex(r => r.Status);
    }
}
