using Malabak.Modules.Venues.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Venues.Application.Reviews;

/// <summary>A player's venue reviews in the personal data export; removed with the account.</summary>
public sealed class VenueReviewsPersonalData : IPersonalDataContributor
{
    private readonly VenuesDbContext _dbContext;

    public VenueReviewsPersonalData(VenuesDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string Section => "venueReviews";

    public async Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await _dbContext.VenueReviews.AsNoTracking().Where(r => r.PlayerId == userId)
            .Select(r => new { r.VenueId, r.Rating, r.Tags, r.Comment, Status = r.Status.ToString(), r.CreatedAtUtc })
            .ToListAsync(cancellationToken);

    public async Task EraseAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _dbContext.VenueReviews.RemoveRange(await _dbContext.VenueReviews.Where(r => r.PlayerId == userId).ToListAsync(cancellationToken));
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
