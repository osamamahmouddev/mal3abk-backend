using System.Security.Cryptography;

namespace Malabak.Modules.Teams.Application.SquadPromo;

/// <summary>Creates and validates public campaign codes that grant no team access or reward by themselves.</summary>
public static partial class SquadPromoInviteCode
{
    public static string Generate()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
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
