using Malabak.Modules.Booking.Application.Abstractions;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Booking.Application;

public sealed class SquadPromoBookingRedemptionReader(IBookingDbContext dbContext) : ISquadPromoBookingRedemptionReader
{
    public Task<DateTime?> GetRedeemedAtUtcAsync(Guid teamId, CancellationToken cancellationToken = default) =>
        dbContext.SquadPromoBookingRedemptions.AsNoTracking()
            .Where(redemption => redemption.TeamId == teamId)
            .Select(redemption => (DateTime?)redemption.RedeemedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
}
