using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

/// <summary>A captaincy hand-over that must be explicitly accepted by the receiving member.</summary>
public sealed class CaptaincyOffer : Entity<Guid>
{
    public const int LifetimeHours = 48;

    public Guid TeamId { get; private set; }
    public Guid FromPlayerId { get; private set; }
    public Guid ToPlayerId { get; private set; }
    public CaptaincyOfferStatus Status { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? RespondedAtUtc { get; private set; }

    private CaptaincyOffer()
    {
    }

    public static CaptaincyOffer Create(Guid teamId, Guid fromPlayerId, Guid toPlayerId, DateTime nowUtc)
    {
        return new CaptaincyOffer
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            FromPlayerId = fromPlayerId,
            ToPlayerId = toPlayerId,
            Status = CaptaincyOfferStatus.Pending,
            ExpiresAtUtc = nowUtc.AddHours(LifetimeHours),
            CreatedAtUtc = nowUtc
        };
    }

    public bool IsPending(DateTime nowUtc) => Status == CaptaincyOfferStatus.Pending && ExpiresAtUtc > nowUtc && !IsDeleted;

    public Result Accept(DateTime nowUtc)
    {
        if (!IsPending(nowUtc))
        {
            return Result.Failure(TeamErrors.CaptaincyOfferExpired);
        }

        Status = CaptaincyOfferStatus.Accepted;
        RespondedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return Result.Success();
    }

    public Result Decline(DateTime nowUtc)
    {
        if (!IsPending(nowUtc))
        {
            return Result.Failure(TeamErrors.CaptaincyOfferExpired);
        }

        Status = CaptaincyOfferStatus.Declined;
        RespondedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return Result.Success();
    }

    public Result Cancel(DateTime nowUtc)
    {
        if (!IsPending(nowUtc))
        {
            return Result.Failure(TeamErrors.CaptaincyOfferExpired);
        }

        Status = CaptaincyOfferStatus.Cancelled;
        RespondedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return Result.Success();
    }

    public bool ExpireIfNeeded(DateTime nowUtc)
    {
        if (Status != CaptaincyOfferStatus.Pending || ExpiresAtUtc > nowUtc)
        {
            return false;
        }

        Status = CaptaincyOfferStatus.Expired;
        RespondedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return true;
    }
}
