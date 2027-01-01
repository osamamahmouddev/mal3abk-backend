namespace Malabak.SharedKernel.Contracts;

public sealed record SquadPromoRewardStatus(
    string Status,
    string ReasonCode,
    bool FeatureEnabled,
    bool IsQualified,
    bool CanRedeem,
    int ActiveTeamMembers,
    int RequiredTeamMembers,
    int AttributedActiveMembers,
    int RequiredAttributedMembers,
    int DiscountPercent,
    DateTime? QualifiedAtUtc,
    DateTime? ConsumedAtUtc);

public interface ISquadPromoRewardService
{
    Task<Result<SquadPromoRewardStatus>> GetStatusAsync(
        Guid teamId,
        Guid playerId,
        CancellationToken cancellationToken = default);
}

public interface ISquadPromoBookingRedemptionReader
{
    Task<DateTime?> GetRedeemedAtUtcAsync(Guid teamId, CancellationToken cancellationToken = default);
}
