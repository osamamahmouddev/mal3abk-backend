using Malabak.SharedKernel;

namespace Malabak.SharedKernel.Events;

public sealed record SquadPromoBookingRewardConsumedDomainEvent(
    Guid TeamId,
    Guid BookingId,
    DateTime RedeemedAtUtc) : DomainEvent;
