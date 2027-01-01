using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Domain.Events;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.SquadPromo;

public sealed class SquadPromoQualificationService : ISquadPromoQualificationService,
    IDomainEventHandler<TeamMemberJoinedDomainEvent>
{
    private const int _requiredExternalReferrals = 4;
    private readonly ITeamsDbContext _dbContext;
    private readonly IFeatureFlags _featureFlags;
    private readonly IClock _clock;

    public SquadPromoQualificationService(ITeamsDbContext dbContext, IFeatureFlags featureFlags, IClock clock)
    {
        _dbContext = dbContext;
        _featureFlags = featureFlags;
        _clock = clock;
    }

    public async Task HandleAsync(TeamMemberJoinedDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        await EvaluateTeamAsync(domainEvent.TeamId, cancellationToken);
    }

    public async Task EvaluateTeamAsync(Guid teamId, CancellationToken cancellationToken = default)
    {
        if (teamId == Guid.Empty || !await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Referrals, cancellationToken))
        {
            return;
        }

        if (await _dbContext.SquadPromoQualifications.AnyAsync(qualification => qualification.TeamId == teamId, cancellationToken))
        {
            return;
        }

        var team = await _dbContext.Teams.AsNoTracking()
            .Where(candidate => candidate.Id == teamId)
            .Select(candidate => new { candidate.Id, candidate.CaptainId })
            .FirstOrDefaultAsync(cancellationToken);
        if (team is null)
        {
            return;
        }

        var captainIsActive = await _dbContext.TeamMembers.AsNoTracking()
            .AnyAsync(member => member.TeamId == teamId && member.PlayerId == team.CaptainId && member.IsActive,
                cancellationToken);
        if (!captainIsActive)
        {
            return;
        }

        var activeReferredMemberCount = await _dbContext.SquadPromoReferrals.AsNoTracking()
            .Where(referral => referral.TeamId == teamId && referral.ReferredPlayerId != team.CaptainId)
            .Join(
                _dbContext.TeamMembers.AsNoTracking().Where(member => member.TeamId == teamId && member.IsActive),
                referral => referral.ReferredPlayerId,
                member => member.PlayerId,
                (_, member) => member.PlayerId)
            .Distinct()
            .CountAsync(cancellationToken);

        if (activeReferredMemberCount < _requiredExternalReferrals)
        {
            return;
        }

        var qualificationResult = SquadPromoQualification.Create(teamId, _clock.UtcNow, activeReferredMemberCount + 1);
        if (qualificationResult.IsFailure)
        {
            return;
        }

        var qualification = qualificationResult.Value;
        _dbContext.SquadPromoQualifications.Add(qualification);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var entry = _dbContext.ChangeTracker.Entries<SquadPromoQualification>()
                .FirstOrDefault(candidate => ReferenceEquals(candidate.Entity, qualification));
            if (entry is not null)
            {
                entry.State = EntityState.Detached;
            }

            if (await _dbContext.SquadPromoQualifications.AsNoTracking()
                    .AnyAsync(existing => existing.TeamId == teamId, cancellationToken))
            {
                return;
            }

            throw;
        }
    }
}
