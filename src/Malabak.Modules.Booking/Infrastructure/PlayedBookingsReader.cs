using Malabak.Modules.Booking.Domain;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Booking.Infrastructure;

/// <summary>
/// Played means confirmed by the venue and over. Completed counts too, though nothing marks bookings completed while the
/// background jobs are off, so a confirmed booking whose end has passed is the reliable signal.
/// </summary>
public sealed class PlayedBookingsReader : IPlayedBookingsReader
{
    private static readonly BookingStatus[] _played = [BookingStatus.Confirmed, BookingStatus.Completed];

    private readonly BookingDbContext _dbContext;

    public PlayedBookingsReader(BookingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<PlayedBooking?> GetAsync(Guid bookingId, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        _dbContext.Bookings.AsNoTracking()
            .Where(b => b.Id == bookingId && _played.Contains(b.Status) && b.EndUtc <= nowUtc)
            .Select(b => new PlayedBooking(b.Id, b.VenueId, b.PlayerId, b.StartUtc, b.EndUtc))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PlayedBooking>> GetPlayedSinceAsync(
        Guid playerId, DateTime sinceUtc, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        await _dbContext.Bookings.AsNoTracking()
            .Where(b => b.PlayerId == playerId && _played.Contains(b.Status) && b.EndUtc > sinceUtc && b.EndUtc <= nowUtc)
            .OrderByDescending(b => b.EndUtc)
            .Select(b => new PlayedBooking(b.Id, b.VenueId, b.PlayerId, b.StartUtc, b.EndUtc))
            .ToListAsync(cancellationToken);

    public Task<int> CountPlayedAsync(Guid playerId, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        _dbContext.Bookings.AsNoTracking()
            .CountAsync(b => b.PlayerId == playerId && _played.Contains(b.Status) && b.EndUtc <= nowUtc, cancellationToken);
}
