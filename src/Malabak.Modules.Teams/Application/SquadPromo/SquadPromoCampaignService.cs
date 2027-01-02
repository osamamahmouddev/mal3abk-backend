using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.SquadPromo;

public sealed class SquadPromoCampaignService : ISquadPromoCampaignService, IDomainEventHandler<SquadPromoAccountRegisteredDomainEvent>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IFeatureFlags _featureFlags;
    private readonly IClock _clock;
    private readonly ISquadPromoQualificationService _qualificationService;

    public SquadPromoCampaignService(
        ITeamsDbContext dbContext,
        IFeatureFlags featureFlags,
        IClock clock,
        ISquadPromoQualificationService qualificationService)
    {
        _dbContext = dbContext;
        _featureFlags = featureFlags;
        _clock = clock;
        _qualificationService = qualificationService;
    }

    public async Task<Result<SquadPromoInviteCreated>> CreateInviteAsync(
        Guid teamId,
        Guid playerId,
        CancellationToken cancellationToken = default)
    {
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken))
        {
            return Result.Failure<SquadPromoInviteCreated>(SquadPromoErrors.Disabled);
        }

        var isActiveMember = await _dbContext.TeamMembers
            .AsNoTracking()
            .AnyAsync(member => member.TeamId == teamId && member.PlayerId == playerId && member.IsActive, cancellationToken);
        if (!isActiveMember)
        {
            return Result.Failure<SquadPromoInviteCreated>(SquadPromoErrors.NotActiveMember);
        }

        // A member shares one link: asking again returns it, so the link they already sent keeps working.
        var active = await _dbContext.SquadPromoInvites
            .AsNoTracking()
            .Where(candidate => candidate.TeamId == teamId && candidate.CreatedByPlayerId == playerId && candidate.RevokedAtUtc == null)
            .OrderBy(candidate => candidate.CreatedAtUtc)
            .Select(candidate => new SquadPromoInviteCreated(candidate.Id, candidate.InviteCode))
            .FirstOrDefaultAsync(cancellationToken);
        if (active is not null)
        {
            return Result.Success(active);
        }

        var code = SquadPromoInviteCode.Generate();
        var invite = SquadPromoInvite.Create(teamId, playerId, code, _clock.UtcNow);
        _dbContext.SquadPromoInvites.Add(invite);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(new SquadPromoInviteCreated(invite.Id, code));
    }

    public async Task<Result> RevokeInviteAsync(
        Guid teamId,
        Guid inviteId,
        Guid playerId,
        CancellationToken cancellationToken = default)
    {
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken))
        {
            return Result.Failure(SquadPromoErrors.Disabled);
        }

        var invite = await _dbContext.SquadPromoInvites.FirstOrDefaultAsync(
            candidate => candidate.Id == inviteId && candidate.TeamId == teamId && candidate.CreatedByPlayerId == playerId,
            cancellationToken);
        if (invite is null) return Result.Failure(SquadPromoErrors.InviteNotFound);

        invite.Revoke(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<bool>> RecordNewPlayerReferralAsync(
        Guid playerId,
        string? publicCode,
        CancellationToken cancellationToken = default)
    {
        if (playerId == Guid.Empty || !await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken))
        {
            return Result.Success(false);
        }

        string normalizedCode;
        try
        {
            normalizedCode = SquadPromoInviteCode.Normalize(publicCode);
        }
        catch (ArgumentException)
        {
            return Result.Success(false);
        }

        var invite = await _dbContext.SquadPromoInvites
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.InviteCode == normalizedCode && candidate.RevokedAtUtc == null, cancellationToken);
        if (invite is null || invite.CreatedByPlayerId == playerId)
        {
            return Result.Success(false);
        }

        var existingReferralTeamId = await _dbContext.SquadPromoReferrals
            .AsNoTracking()
            .Where(referral => referral.ReferredPlayerId == playerId)
            .Select(referral => (Guid?)referral.TeamId)
            .FirstOrDefaultAsync(cancellationToken);
        if (existingReferralTeamId.HasValue)
        {
            await _qualificationService.EvaluateTeamAsync(existingReferralTeamId.Value, cancellationToken);
            return Result.Success(false);
        }

        var referral = SquadPromoReferral.Create(invite.TeamId, invite.Id, playerId, _clock.UtcNow);
        _dbContext.SquadPromoReferrals.Add(referral);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            await _qualificationService.EvaluateTeamAsync(invite.TeamId, cancellationToken);
            return Result.Success(true);
        }
        catch (DbUpdateException)
        {
            var trackedReferral = _dbContext.ChangeTracker.Entries<SquadPromoReferral>()
                .FirstOrDefault(entry => ReferenceEquals(entry.Entity, referral));
            if (trackedReferral is not null) trackedReferral.State = EntityState.Detached;
            var existingReferralTeamIdAfterRace = await _dbContext.SquadPromoReferrals
                .AsNoTracking()
                .Where(existing => existing.ReferredPlayerId == playerId)
                .Select(existing => (Guid?)existing.TeamId)
                .FirstOrDefaultAsync(cancellationToken);
            if (existingReferralTeamIdAfterRace.HasValue)
            {
                await _qualificationService.EvaluateTeamAsync(existingReferralTeamIdAfterRace.Value, cancellationToken);
                return Result.Success(false);
            }
            throw;
        }
    }

    public async Task HandleAsync(SquadPromoAccountRegisteredDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        await RecordNewPlayerReferralAsync(domainEvent.PlayerId, domainEvent.PublicCampaignCode, cancellationToken);
    }

    public async Task<Result> ValidateInviteAsync(string? publicCode, CancellationToken cancellationToken = default)
    {
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken))
        {
            return Result.Failure(SquadPromoErrors.Disabled);
        }

        return await FindTeamAsync(publicCode, cancellationToken) is null
            ? Result.Failure(SquadPromoErrors.InviteNotFound)
            : Result.Success();
    }

    public async Task<Guid?> FindTeamAsync(string? publicCode, CancellationToken cancellationToken = default)
    {
        string normalizedCode;
        try
        {
            normalizedCode = SquadPromoInviteCode.Normalize(publicCode);
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken))
        {
            return null;
        }

        return await _dbContext.SquadPromoInvites
            .AsNoTracking()
            .Where(invite => invite.InviteCode == normalizedCode && invite.RevokedAtUtc == null)
            .Where(invite => _dbContext.TeamMembers.Any(member =>
                member.TeamId == invite.TeamId && member.PlayerId == invite.CreatedByPlayerId && member.IsActive))
            .Select(invite => (Guid?)invite.TeamId)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
