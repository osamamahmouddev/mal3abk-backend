using Malabak.Modules.Booking.Domain;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Booking.Infrastructure;

public sealed class UpcomingBookingsReader : IUpcomingBookingsReader, IBookingActivityReader
{
    // Completed remains valid for match result submission: the booking job may complete it after the final whistle.
    private static readonly BookingStatus[] _slotHoldingStatuses =
        [BookingStatus.PendingDeposit, BookingStatus.ProofSubmitted, BookingStatus.UnderReview, BookingStatus.Confirmed, BookingStatus.Completed];

    private readonly BookingDbContext _dbContext;

    public UpcomingBookingsReader(BookingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<UpcomingBookingRef>> GetActiveAsync(
        IReadOnlyCollection<Guid> pitchIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        var bookings = await _dbContext.Bookings.AsNoTracking()
            .Where(b => pitchIds.Contains(b.PitchId) && b.EndUtc > fromUtc && b.StartUtc < toUtc && _slotHoldingStatuses.Contains(b.Status))
            .OrderBy(b => b.StartUtc)
            .Select(b => new { b.Id, b.BookingReference, b.PitchId, b.StartUtc, b.EndUtc, b.Status, b.HoldExpiresAtUtc })
            .ToListAsync(cancellationToken);

        return bookings.Select(b => new UpcomingBookingRef(b.Id, b.BookingReference, b.PitchId, b.StartUtc, b.EndUtc, b.Status.ToString(),
            b.Status == BookingStatus.PendingDeposit ? b.HoldExpiresAtUtc : null)).ToList();
    }

    public async Task<IReadOnlySet<Guid>> GetHoldingAsync(IReadOnlyCollection<Guid> bookingIds, CancellationToken cancellationToken = default)
    {
        if (bookingIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var holding = await _dbContext.Bookings.AsNoTracking()
            .Where(b => bookingIds.Contains(b.Id) && _slotHoldingStatuses.Contains(b.Status))
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);
        return holding.ToHashSet();
    }
}
