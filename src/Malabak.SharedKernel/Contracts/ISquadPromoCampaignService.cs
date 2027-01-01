using Malabak.SharedKernel;

namespace Malabak.SharedKernel.Contracts;

/// <summary>Public Teams-module contract used by API endpoints for squad campaign links and new-player attribution.</summary>
public interface ISquadPromoCampaignService
{
    Task<Result<SquadPromoInviteCreated>> CreateInviteAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default);

    Task<Result> RevokeInviteAsync(Guid teamId, Guid inviteId, Guid playerId, CancellationToken cancellationToken = default);

    Task<Result<bool>> RecordNewPlayerReferralAsync(Guid playerId, string? publicCode, CancellationToken cancellationToken = default);

    Task<Result> ValidateInviteAsync(string? publicCode, CancellationToken cancellationToken = default);
}

public sealed record SquadPromoInviteCreated(Guid InviteId, string Code);
