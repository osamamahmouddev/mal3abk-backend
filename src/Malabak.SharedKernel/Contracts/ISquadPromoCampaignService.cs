using Malabak.SharedKernel;

namespace Malabak.SharedKernel.Contracts;

/// <summary>Public Teams-module contract used by API endpoints for squad campaign links and new-player attribution.</summary>
public interface ISquadPromoCampaignService
{
    Task<Result<SquadPromoInviteCreated>> CreateInviteAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default);

    Task<Result> RevokeInviteAsync(Guid teamId, Guid inviteId, Guid playerId, CancellationToken cancellationToken = default);

    Task<Result<bool>> RecordNewPlayerReferralAsync(Guid playerId, string? publicCode, CancellationToken cancellationToken = default);

    Task<Result> ValidateInviteAsync(string? publicCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// The team a usable campaign code leads to, or null. A code is usable while it is not revoked, its creator is still an
    /// active member of the team, and the referrals feature is on.
    /// </summary>
    Task<Guid?> FindTeamAsync(string? publicCode, CancellationToken cancellationToken = default);
}

public sealed record SquadPromoInviteCreated(Guid InviteId, string Code);
