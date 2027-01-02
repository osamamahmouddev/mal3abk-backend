using Malabak.Modules.Booking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Booking.Infrastructure.Configurations;

public sealed class SquadPromoBookingRedemptionConfiguration : IEntityTypeConfiguration<SquadPromoBookingRedemption>
{
    public void Configure(EntityTypeBuilder<SquadPromoBookingRedemption> builder)
    {
        builder.ToTable("squad_promo_booking_redemptions");
        builder.HasKey(redemption => redemption.Id);
        builder.HasIndex(redemption => redemption.TeamId)
            .IsUnique()
            .HasDatabaseName("UX_squad_promo_booking_redemptions_team");
        builder.HasIndex(redemption => redemption.BookingId)
            .IsUnique()
            .HasDatabaseName("UX_squad_promo_booking_redemptions_booking");
        builder.HasOne<Malabak.Modules.Booking.Domain.Booking>()
            .WithOne()
            .HasForeignKey<SquadPromoBookingRedemption>(redemption => redemption.BookingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
