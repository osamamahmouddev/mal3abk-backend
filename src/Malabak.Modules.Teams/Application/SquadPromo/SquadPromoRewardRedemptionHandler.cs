using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.SquadPromo;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application;

public sealed class SquadPromoRewardRedemptionHandler(ITeamsDbContext dbContext) :
    IDomainEventHandler<SquadPromoBookingRewardConsumedDomainEvent>
{
    public async Task HandleAsync(
        SquadPromoBookingRewardConsumedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        var reward = await dbContext.SquadPromoRewards
            .FirstOrDefaultAsync(candidate => candidate.TeamId == domainEvent.TeamId, cancellationToken);
        if (reward is null)
        {
            throw new InvalidOperationException("A squad promo booking redemption has no matching team reward.");
        }

        var consumed = reward.Consume(domainEvent.BookingId, domainEvent.RedeemedAtUtc);
        if (consumed.IsFailure)
        {
            if (consumed.Error.Code == "Teams.SquadPromoRewardAlreadyConsumed")
            {
                return;
            }

            throw new InvalidOperationException("The squad promo reward could not be consumed.");
        }

        if (consumed.Value)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
