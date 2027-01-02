using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Domain.Events;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.SquadPromo;

public sealed class SquadPromoRewardIssuer : IDomainEventHandler<SquadPromoQualifiedDomainEvent>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;
    private readonly IAuditLog _auditLog;

    public SquadPromoRewardIssuer(ITeamsDbContext dbContext, IClock clock, IAuditLog auditLog)
    {
        _dbContext = dbContext;
        _clock = clock;
        _auditLog = auditLog;
    }

    public async Task HandleAsync(SquadPromoQualifiedDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var alreadyIssued = await _dbContext.SquadPromoRewards.AsNoTracking()
            .AnyAsync(reward => reward.TeamId == domainEvent.TeamId || reward.QualificationId == domainEvent.QualificationId,
                cancellationToken);
        if (alreadyIssued)
        {
            return;
        }

        var result = SquadPromoReward.Issue(domainEvent.TeamId, domainEvent.QualificationId, _clock.UtcNow);
        if (result.IsFailure)
        {
            return;
        }

        var reward = result.Value;
        _dbContext.SquadPromoRewards.Add(reward);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var entry = _dbContext.ChangeTracker.Entries<SquadPromoReward>()
                .FirstOrDefault(candidate => ReferenceEquals(candidate.Entity, reward));
            if (entry is not null)
            {
                entry.State = EntityState.Detached;
            }

            var exists = await _dbContext.SquadPromoRewards.AsNoTracking()
                .AnyAsync(candidate => candidate.TeamId == domainEvent.TeamId
                    || candidate.QualificationId == domainEvent.QualificationId, cancellationToken);
            if (exists)
            {
                return;
            }

            throw;
        }

        await _auditLog.RecordAsync(new AuditEntry(
            "squad_promo.reward_issued",
            "SquadPromoReward",
            domainEvent.TeamId.ToString("D"),
            null,
            AuditActorType.System,
            After: new { reward.DiscountPercent, UsageLimit = 1 }), cancellationToken);
    }
}
