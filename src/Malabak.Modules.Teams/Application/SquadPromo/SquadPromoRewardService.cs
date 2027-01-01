using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.SquadPromo;

public sealed class SquadPromoRewardService : ISquadPromoRewardService
{
    private const int _requiredTeamMembers = 5;
    private const int _requiredAttributedMembers = 4;
    private readonly ITeamsDbContext _dbContext;
    private readonly IFeatureFlags _featureFlags;
    private readonly ISquadPromoBookingRedemptionReader _bookingRedemptions;

    public SquadPromoRewardService(
        ITeamsDbContext dbContext,
        IFeatureFlags featureFlags,
        ISquadPromoBookingRedemptionReader bookingRedemptions)
    {
        _dbContext = dbContext;
        _featureFlags = featureFlags;
        _bookingRedemptions = bookingRedemptions;
    }

    public async Task<Result<SquadPromoRewardStatus>> GetStatusAsync(
        Guid teamId,
        Guid playerId,
        CancellationToken cancellationToken = default)
    {
        var isActiveMember = await _dbContext.TeamMembers.AsNoTracking()
            .AnyAsync(member => member.TeamId == teamId && member.PlayerId == playerId && member.IsActive, cancellationToken);
        if (!isActiveMember)
        {
            return Result.Failure<SquadPromoRewardStatus>(SquadPromoErrors.NotActiveMember);
        }

        var team = await _dbContext.Teams.AsNoTracking()
            .Where(candidate => candidate.Id == teamId)
            .Select(candidate => new { candidate.Id, candidate.CaptainId })
            .FirstOrDefaultAsync(cancellationToken);
        if (team is null)
        {
            return Result.Failure<SquadPromoRewardStatus>(SquadPromoErrors.NotActiveMember);
        }

        var featureEnabled = await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken);
        var activeTeamMembers = await _dbContext.TeamMembers.AsNoTracking()
            .CountAsync(member => member.TeamId == teamId && member.IsActive, cancellationToken);
        var attributedActiveMembers = await _dbContext.SquadPromoReferrals.AsNoTracking()
            .Where(referral => referral.TeamId == teamId && referral.ReferredPlayerId != team.CaptainId)
            .Join(
                _dbContext.TeamMembers.AsNoTracking().Where(member => member.TeamId == teamId && member.IsActive),
                referral => referral.ReferredPlayerId,
                member => member.PlayerId,
                (_, member) => member.PlayerId)
            .Distinct()
            .CountAsync(cancellationToken);
        var qualification = await _dbContext.SquadPromoQualifications.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.TeamId == teamId, cancellationToken);
        var reward = await _dbContext.SquadPromoRewards.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.TeamId == teamId, cancellationToken);
        var redemptionAtUtc = await _bookingRedemptions.GetRedeemedAtUtcAsync(teamId, cancellationToken);
        var consumedAtUtc = reward?.ConsumedAtUtc ?? redemptionAtUtc;

        var isQualified = qualification is not null;
        var status = "in_progress";
        if (!featureEnabled)
        {
            status = "feature_disabled";
        }
        else if (consumedAtUtc is not null)
        {
            status = "consumed";
        }
        else if (reward is not null)
        {
            status = "available";
        }
        else if (isQualified)
        {
            status = "issuing";
        }
        var reasonCode = status switch
        {
            "feature_disabled" => "referrals_disabled",
            "consumed" => "reward_already_used",
            "available" => "reward_ready",
            "issuing" => "reward_being_prepared",
            _ => "need_four_referred_members"
        };

        return Result.Success(new SquadPromoRewardStatus(
            status,
            reasonCode,
            featureEnabled,
            isQualified,
            featureEnabled && reward is not null && consumedAtUtc is null,
            activeTeamMembers,
            _requiredTeamMembers,
            attributedActiveMembers,
            _requiredAttributedMembers,
            reward?.DiscountPercent ?? SquadPromoReward.DiscountPercentValue,
            qualification?.QualifiedAtUtc,
            consumedAtUtc));
    }
}
