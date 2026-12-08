using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

/// <summary>
/// A pitch that is not on Malabak, picked by the teams themselves: a name, where it is and the number to call. The teams
/// book it by phone outside the app; a member then marks the match's venue as booked.
/// </summary>
public sealed record ExternalVenue(string Name, double Latitude, double Longitude, string PhoneNumber)
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 120;
    public const int MinPhoneDigits = 7;
    public const int MaxPhoneDigits = 15;
    public const int MaxPhoneLength = MaxPhoneDigits + 1;

    /// <summary>0,0 is what an unset map pin sends; nobody plays football in the Gulf of Guinea.</summary>
    private const double _nullIslandTolerance = 0.0001;

    /// <summary>
    /// Validates and normalises a venue the teams typed in: trimmed name, coordinates on the globe (not 0,0), and a phone
    /// number reduced to digits with an optional leading <c>+</c>.
    /// </summary>
    public static Result<ExternalVenue> Create(string? name, double? latitude, double? longitude, string? phoneNumber)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is < MinNameLength or > MaxNameLength)
        {
            return Result.Failure<ExternalVenue>(ExternalVenueErrors.InvalidName);
        }

        if (latitude is not { } lat || longitude is not { } lng
            || !double.IsFinite(lat) || !double.IsFinite(lng)
            || lat is < -90 or > 90 || lng is < -180 or > 180
            || (Math.Abs(lat) < _nullIslandTolerance && Math.Abs(lng) < _nullIslandTolerance))
        {
            return Result.Failure<ExternalVenue>(ExternalVenueErrors.InvalidLocation);
        }

        var phone = NormalizePhone(phoneNumber);
        if (phone is null)
        {
            return Result.Failure<ExternalVenue>(ExternalVenueErrors.InvalidPhone);
        }

        return Result.Success(new ExternalVenue(trimmedName, Math.Round(lat, 6), Math.Round(lng, 6), phone));
    }

    /// <summary>Digits with an optional leading <c>+</c>; spaces, dashes, dots and brackets are dropped. Null when invalid.</summary>
    public static string? NormalizePhone(string? phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            return null;
        }

        var trimmed = phoneNumber.Trim();
        var plus = trimmed.StartsWith('+');
        var digits = new System.Text.StringBuilder(trimmed.Length);
        foreach (var c in plus ? trimmed[1..] : trimmed)
        {
            if (char.IsAsciiDigit(c))
            {
                digits.Append(c);
            }
            else if (c is not (' ' or '-' or '.' or '(' or ')'))
            {
                return null;
            }
        }

        if (digits.Length is < MinPhoneDigits or > MaxPhoneDigits)
        {
            return null;
        }

        return plus ? "+" + digits : digits.ToString();
    }
}

/// <summary>Whether a match still needs its pitch booked. Only an external venue is booked outside the app.</summary>
public enum VenueBookingStatus
{
    NotRequired = 0,
    Pending = 1,
    Confirmed = 2
}

public static class ExternalVenueErrors
{
    public static readonly Error InvalidName = Error.Validation(
        "ExternalVenue.InvalidName",
        $"The venue name must be {ExternalVenue.MinNameLength} to {ExternalVenue.MaxNameLength} characters.");

    public static readonly Error InvalidLocation = Error.Validation(
        "ExternalVenue.InvalidLocation",
        "Pick the venue's location on the map.");

    public static readonly Error InvalidPhone = Error.Validation(
        "ExternalVenue.InvalidPhone",
        $"Enter the venue's phone number ({ExternalVenue.MinPhoneDigits} to {ExternalVenue.MaxPhoneDigits} digits).");

    public static readonly Error VenueConflict = Error.Validation(
        "ExternalVenue.VenueConflict",
        "Choose either a venue on Malabak or another venue, not both.");

    public static readonly Error NotExternal = Error.Validation(
        "ExternalVenue.NotExternal",
        "Only a match at a venue outside Malabak is booked by the teams.");

    public static readonly Error AlreadyConfirmed = Error.Conflict(
        "ExternalVenue.AlreadyConfirmed",
        "The venue booking is already confirmed.");

    public static readonly Error NotConfirmed = Error.Conflict(
        "ExternalVenue.NotConfirmed",
        "The venue booking has not been confirmed yet.");

    public static readonly Error NotTeamMember = Error.Forbidden(
        "ExternalVenue.NotTeamMember",
        "Only a member of one of the two teams can update the venue booking.");
}
