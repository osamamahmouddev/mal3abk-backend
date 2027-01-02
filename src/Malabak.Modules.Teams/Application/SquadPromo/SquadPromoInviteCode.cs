using System.Security.Cryptography;

namespace Malabak.Modules.Teams.Application.SquadPromo;

/// <summary>Creates and validates public campaign codes. A code shows its team and lets a signed-in player join it, never the reward itself.</summary>
public static partial class SquadPromoInviteCode
{
    public const int Length = 32;

    public static string Generate()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(Length / 2));
    }

    public static string Normalize(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        if (normalized is null || !CodePattern().IsMatch(normalized))
        {
            throw new ArgumentException("The campaign code is malformed.", nameof(code));
        }

        return normalized;
    }

    [System.Text.RegularExpressions.GeneratedRegex("^[A-F0-9]{32}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex CodePattern();
}
