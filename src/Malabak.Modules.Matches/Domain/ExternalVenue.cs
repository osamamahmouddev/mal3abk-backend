using System.Text.RegularExpressions;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

/// <summary>
/// A pitch that is not on Malabak, picked by the teams themselves: a name, where it is and the number to call. The teams
/// book it by phone outside the app; a member then marks the match's venue as booked.
/// </summary>
public sealed partial record ExternalVenue(string Name, double Latitude, double Longitude, string PhoneNumber)
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 120;
    public const int MaxPhoneLength = 16;

    /// <summary>0,0 is what an unset map pin sends; nobody plays football in the Gulf of Guinea.</summary>
    private const double _nullIslandTolerance = 0.0001;

    /// <summary>
    /// Validates and normalises a venue the teams typed in: trimmed name, coordinates on the globe (not 0,0), and an
    /// Egyptian phone number in national form.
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

    /// <summary>
    /// The number in national form (<c>01001234567</c>, <c>0225551234</c>) however it was written: <c>+20</c> or <c>0020</c>,
    /// spaces, dashes, brackets or Arabic-Indic digits. Null unless it is an Egyptian mobile (010/011/012/015 and 8 digits)
    /// or landline (02 and 8 digits for Cairo and Giza, 03 and 7 for Alexandria, a two-digit area code and 7 elsewhere).
    /// </summary>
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
            if (char.IsDigit(c))
            {
                digits.Append((char)('0' + (int)char.GetNumericValue(c)));
            }
            else if (c is not (' ' or '-' or '.' or '(' or ')'))
            {
                return null;
            }
        }

        var number = digits.ToString();
        if (plus || number.StartsWith("0020", StringComparison.Ordinal))
        {
            var country = plus ? 2 : 4;
            if (!number[(plus ? 0 : 2)..].StartsWith("20", StringComparison.Ordinal))
            {
                return null;
            }

            number = "0" + number[country..];
        }
        else if (number.StartsWith("20", StringComparison.Ordinal) && number.Length >= 11)
        {
            number = "0" + number[2..];
        }

        return EgyptianNumber().IsMatch(number) ? number : null;
    }

    [GeneratedRegex(@"^0(?:1[0125]\d{8}|2\d{8}|3\d{7}|[4-9]\d{8})$", RegexOptions.CultureInvariant)]
    private static partial Regex EgyptianNumber();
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
        "Enter the pitch's Egyptian mobile (010/011/012/015) or landline number.");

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
