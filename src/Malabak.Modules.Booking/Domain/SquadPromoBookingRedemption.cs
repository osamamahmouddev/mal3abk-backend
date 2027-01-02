using Malabak.SharedKernel;
using Malabak.SharedKernel.Events;

namespace Malabak.Modules.Booking.Domain;

/// <summary>Booking-side consumption ledger. The unique team index prevents a second discounted booking.</summary>
public sealed class SquadPromoBookingRedemption : Entity<Guid>
{
    public Guid TeamId { get; private set; }
    public Guid BookingId { get; private set; }
    public DateTime RedeemedAtUtc { get; private set; }

    private SquadPromoBookingRedemption() { }

    public static Result<SquadPromoBookingRedemption> Create(Guid teamId, Guid bookingId, DateTime redeemedAtUtc)
    {
        if (teamId == Guid.Empty || bookingId == Guid.Empty)
        {
            return Result.Failure<SquadPromoBookingRedemption>(Error.Validation(
                "Booking.InvalidSquadPromoRedemption", "A valid team and booking are required to redeem a squad promo reward."));
        }

        var redemption = new SquadPromoBookingRedemption
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            BookingId = bookingId,
            RedeemedAtUtc = redeemedAtUtc,
            CreatedAtUtc = redeemedAtUtc
        };
        redemption.RaiseDomainEvent(new SquadPromoBookingRewardConsumedDomainEvent(teamId, bookingId, redeemedAtUtc));
        return Result.Success(redemption);
    }
}
