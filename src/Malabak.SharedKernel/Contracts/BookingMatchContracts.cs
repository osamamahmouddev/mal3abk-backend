using Malabak.SharedKernel;

namespace Malabak.SharedKernel.Contracts;

public sealed record BookingMatchLinkDetails(
    Guid BookingId,
    Guid PlayerId,
    Guid VenueId,
    Guid PitchId,
    DateTime StartUtc,
    DateTime EndUtc,
    string Status);

/// <summary>Validates that a booking belongs to the caller and exactly covers a scheduled match slot.</summary>
public interface IBookingMatchLinkValidator
{
    Task<Result<BookingMatchLinkDetails>> ValidateForMatchAsync(
        Guid bookingId,
        Guid playerId,
        Guid venueId,
        Guid pitchId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken = default);
}
