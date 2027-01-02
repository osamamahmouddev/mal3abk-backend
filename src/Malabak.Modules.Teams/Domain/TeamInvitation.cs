using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

/// <summary>A targeted invitation issued to one player.</summary>
public sealed class TeamInvitation : Entity<Guid>
{
    public Guid TeamId { get; private set; }
    public Guid InviterPlayerId { get; private set; }
    public Guid InvitedPlayerId { get; private set; }
    public string InviteCode { get; private set; } = string.Empty;
    public TeamInvitationStatus Status { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }

    private TeamInvitation() { }

    public static TeamInvitation Create(Guid teamId, Guid inviterPlayerId, Guid invitedPlayerId,
        string inviteCode, DateTime expiresAtUtc, DateTime nowUtc) => new()
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            InviterPlayerId = inviterPlayerId,
            InvitedPlayerId = invitedPlayerId,
            InviteCode = inviteCode.Trim().ToUpperInvariant(),
            Status = TeamInvitationStatus.Pending,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = nowUtc
        };

    public bool ExpireIfNeeded(DateTime nowUtc)
    {
        if (Status != TeamInvitationStatus.Pending || ExpiresAtUtc > nowUtc) return false;
        Status = TeamInvitationStatus.Expired;
        ResolvedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return true;
    }

    public Result Cancel(DateTime nowUtc)
    {
        if (Status != TeamInvitationStatus.Pending) return Result.Failure(TeamErrors.InvitationAlreadyHandled);
        Status = TeamInvitationStatus.Cancelled;
        ResolvedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return Result.Success();
    }

    public Result Accept(DateTime nowUtc)
    {
        if (Status != TeamInvitationStatus.Pending) return Result.Failure(TeamErrors.InvitationAlreadyHandled);
        if (ExpiresAtUtc <= nowUtc)
        {
            ExpireIfNeeded(nowUtc);
            return Result.Failure(TeamErrors.InvitationExpired);
        }
        Status = TeamInvitationStatus.Accepted;
        ResolvedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
        return Result.Success();
    }
}
