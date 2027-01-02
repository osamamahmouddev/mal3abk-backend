using System.Text.RegularExpressions;

namespace Malabak.Modules.Community.Application;

/// <summary>Recognizes explicit URLs and bare public hostnames without treating email addresses as links.</summary>
public static partial class ChatLinkDetector
{
    [GeneratedRegex(
        @"(?i)(?:\bhttps?://[^\s<>]+|\bwww\.[a-z0-9][a-z0-9.-]*\.[a-z]{2,63}(?:/[^\s<>]*)?|(?<![@\w])(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}(?::\d{2,5})?(?:/[^\s<>]*)?)",
        RegexOptions.CultureInvariant)]
    private static partial Regex LinkPattern();

    public static bool ContainsLink(string? body) =>
        !string.IsNullOrWhiteSpace(body) && LinkPattern().IsMatch(body);
}
