using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel.Contracts;

namespace Malabak.Modules.Matches.Application.Common;

public static class MatchMapper
{
    /// <param name="showVenueContact">
    /// True for members of the two teams and staff: they see where an external venue is and its number. Everyone else
    /// sees only its name.
    /// </param>
    public static MatchDto ToDto(
        Match match,
        string homeTeamName,
        string awayTeamName,
        bool showVenueContact,
        MatchBookingReceiptDetails? bookingReceipt = null)
    {
        var external = match.ExternalVenue;
        return new MatchDto(
            match.Id,
            match.ChallengeId,
            match.HomeTeamId,
            homeTeamName,
            match.AwayTeamId,
            awayTeamName,
            match.PitchId,
            match.VenueId,
            match.VenueName,
            match.ScheduledStartUtc,
            match.ScheduledEndUtc,
            match.DurationMinutes,
            match.BookingId,
            match.Status.ToString(),
            match.Outcome.ToString(),
            match.HomeScore,
            match.AwayScore,
            match.ResultStatus.ToString(),
            match.ResultSubmittedByTeamId,
            match.DisputeReason,
            match.DisputedAtUtc,
            match.GetBookingDeepLink(),
            match.Notes,
            match.CreatedAtUtc,
            external is not null,
            showVenueContact && external is not null ? ToDto(external) : null,
            match.VenueBookingStatus.ToString(),
            match.VenueBookedByTeamId,
            match.VenueBookedAtUtc,
            bookingReceipt is null
                ? null
                : new MatchBookingReceiptDto(
                    bookingReceipt.BookingId,
                    bookingReceipt.BookingReference,
                    bookingReceipt.Status,
                    bookingReceipt.DepositAmount,
                    bookingReceipt.OnlinePaidAmount,
                    bookingReceipt.Currency,
                    bookingReceipt.IsDepositPaid,
                    bookingReceipt.PaidAtUtc))
        {
            CancellationKind = match.CancellationKind.ToString(),
            CancellationReason = match.CancellationReason,
            CancelledByTeamId = match.CancelledByTeamId,
            BookingDeadlineUtc = match.BookingDeadlineUtc,
            SlotTakenAtUtc = match.SlotTakenAtUtc,
        };
    }

    public static ExternalVenueDto ToDto(ExternalVenue venue) =>
        new(venue.Name, venue.Latitude, venue.Longitude, venue.PhoneNumber);

    /// <summary>Validates an external venue from a request; success with null when none was given.</summary>
    public static SharedKernel.Result<ExternalVenue?> ToExternalVenue(ExternalVenueRequest? request)
    {
        if (request is null)
        {
            return SharedKernel.Result.Success<ExternalVenue?>(null);
        }

        var venue = ExternalVenue.Create(request.Name, request.Latitude, request.Longitude, request.PhoneNumber);
        return venue.IsSuccess
            ? SharedKernel.Result.Success<ExternalVenue?>(venue.Value)
            : SharedKernel.Result.Failure<ExternalVenue?>(venue.Error);
    }
}
