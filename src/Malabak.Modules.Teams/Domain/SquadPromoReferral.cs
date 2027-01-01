using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

/// <summary>Attributes one newly-created player account to a squad campaign link.</summary>
public sealed class SquadPromoReferral : Entity<Guid>
{
    public Guid TeamId { get; private set; }
    public Guid InviteId { get; private set; }
    public Guid ReferredPlayerId { get; private set; }

    private SquadPromoReferral() { }

    public static SquadPromoReferral Create(Guid teamId, Guid inviteId, Guid referredPlayerId, DateTime nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        TeamId = teamId,
        InviteId = inviteId,
        ReferredPlayerId = referredPlayerId,
        CreatedAtUtc = nowUtc
    };
}
