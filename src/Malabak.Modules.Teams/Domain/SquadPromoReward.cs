using Malabak.Modules.Teams.Domain.Events;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

public sealed class SquadPromoReward : Entity<Guid>
{
    public const int DiscountPercentValue = 15;

    public Guid TeamId { get; private set; }
    public Guid QualificationId { get; private set; }
    public int DiscountPercent { get; private set; }
    public DateTime IssuedAtUtc { get; private set; }
    public DateTime? ConsumedAtUtc { get; private set; }
    public Guid? BookingId { get; private set; }

    private SquadPromoReward() { }

    public static Result<SquadPromoReward> Issue(Guid teamId, Guid qualificationId, DateTime issuedAtUtc)
    {
        if (teamId == Guid.Empty || qualificationId == Guid.Empty)
        {
            return Result.Failure<SquadPromoReward>(SquadPromoRewardErrors.Invalid);
        }

        var reward = new SquadPromoReward
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            QualificationId = qualificationId,
            DiscountPercent = DiscountPercentValue,
            IssuedAtUtc = issuedAtUtc,
            CreatedAtUtc = issuedAtUtc
        };
        reward.RaiseDomainEvent(new SquadPromoRewardIssuedDomainEvent(
            teamId,
            reward.Id,
            qualificationId,
            DiscountPercentValue,
            issuedAtUtc));
        return Result.Success(reward);
    }

    /// <summary>Called by the booking transaction. Replaying the same booking is idempotent.</summary>
    public Result<bool> Consume(Guid bookingId, DateTime consumedAtUtc)
    {
        if (bookingId == Guid.Empty)
        {
            return Result.Failure<bool>(SquadPromoRewardErrors.Invalid);
        }

        if (ConsumedAtUtc.HasValue)
        {
            return BookingId == bookingId
                ? Result.Success(false)
                : Result.Failure<bool>(SquadPromoRewardErrors.AlreadyConsumed);
        }

        BookingId = bookingId;
        ConsumedAtUtc = consumedAtUtc;
        SetUpdatedAt(consumedAtUtc);
        RaiseDomainEvent(new SquadPromoRewardConsumedDomainEvent(TeamId, Id, bookingId, consumedAtUtc));
        return Result.Success(true);
    }
}
