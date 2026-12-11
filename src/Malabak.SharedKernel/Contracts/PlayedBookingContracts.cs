namespace Malabak.SharedKernel.Contracts;

/// <summary>A booking the player actually had: confirmed (or completed) and already over.</summary>
public sealed record PlayedBooking(Guid BookingId, Guid VenueId, Guid PlayerId, DateTime StartUtc, DateTime EndUtc);

/// <summary>Bookings that were played, so a player can rate a venue only after playing there.</summary>
public interface IPlayedBookingsReader
{
    /// <summary>The booking when it was played by now; null when it does not exist or was not played.</summary>
    Task<PlayedBooking?> GetAsync(Guid bookingId, DateTime nowUtc, CancellationToken cancellationToken = default);

    /// <summary>The player's played bookings that ended after <paramref name="sinceUtc"/>, latest first.</summary>
    Task<IReadOnlyList<PlayedBooking>> GetPlayedSinceAsync(Guid playerId, DateTime sinceUtc, DateTime nowUtc, CancellationToken cancellationToken = default);

    /// <summary>How many bookings the player has played in all.</summary>
    Task<int> CountPlayedAsync(Guid playerId, DateTime nowUtc, CancellationToken cancellationToken = default);
}
