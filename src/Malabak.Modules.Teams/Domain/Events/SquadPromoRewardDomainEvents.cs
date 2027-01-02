using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain.Events;

public sealed record SquadPromoRewardIssuedDomainEvent(
    Guid TeamId,
    Guid RewardId,
    Guid QualificationId,
    int DiscountPercent,
    DateTime IssuedAtUtc) : DomainEvent;

public sealed record SquadPromoRewardConsumedDomainEvent(
    Guid TeamId,
    Guid RewardId,
    Guid BookingId,
    DateTime ConsumedAtUtc) : DomainEvent;
