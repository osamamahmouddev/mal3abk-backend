using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

/// <summary>A revocable external campaign link for a team. A signed-in player can join the team with it; the reward depends only on attribution.</summary>
public sealed class SquadPromoInvite : Entity<Guid>
{
    public Guid TeamId { get; private set; }
    public Guid CreatedByPlayerId { get; private set; }
    public string InviteCode { get; private set; } = string.Empty;
    public DateTime? RevokedAtUtc { get; private set; }
    public bool IsActive => !IsDeleted && RevokedAtUtc is null;

    private SquadPromoInvite() { }

    public static SquadPromoInvite Create(Guid teamId, Guid createdByPlayerId, string inviteCode, DateTime nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        CreatedByPlayerId = createdByPlayerId,
        InviteCode = inviteCode,
        CreatedAtUtc = nowUtc
    };

    public void Revoke(DateTime nowUtc)
    {
        if (RevokedAtUtc.HasValue) return;
        RevokedAtUtc = nowUtc;
        SetUpdatedAt(nowUtc);
    }
}
