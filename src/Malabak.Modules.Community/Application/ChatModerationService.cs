using System.Text;
using System.Text.RegularExpressions;
using Malabak.Modules.Community.Domain;
using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Application;

public static class ChatModerationService
{
    // This list is intentionally small and reviewed. The service is extensible for a later provider integration.
    private static readonly string[] _prohibitedTokens =
    [
        "كس", "شرموط", "متناك", "سكس", "fuck", "shit", "bitch", "porn"
    ];

    public static Result<string> ValidateAndNormalize(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return Result.Failure<string>(ChatErrors.EmptyMessage);
        }

        var normalized = Normalize(body);
        if (normalized.Length > ChatMessage.MaxBodyLength)
        {
            return Result.Failure<string>(ChatErrors.MessageTooLong);
        }

        var compact = normalized.Replace(" ", string.Empty, StringComparison.Ordinal);
        if (ContainsLink(normalized) || _prohibitedTokens.Any(compact.Contains))
        {
            return Result.Failure<string>(ChatErrors.MessageRejected);
        }

        return Result.Success(normalized);
    }

    private static string Normalize(string body)
    {
        var builder = new StringBuilder(body.Normalize(NormalizationForm.FormKC).Length);
        foreach (var character in body.Normalize(NormalizationForm.FormKC))
        {
            if (char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.Format)
            {
                continue;
            }

            builder.Append(character switch
            {
                'أ' or 'إ' or 'آ' => 'ا',
                'ى' => 'ي',
                'ة' => 'ه',
                _ => char.ToLowerInvariant(character)
            });
        }

        return Regex.Replace(builder.ToString().Trim(), @"\s+", " ");
    }

    private static bool ContainsLink(string body) =>
        body.Contains("http://", StringComparison.OrdinalIgnoreCase)
        || body.Contains("https://", StringComparison.OrdinalIgnoreCase)
        || body.Contains("www.", StringComparison.OrdinalIgnoreCase)
        || body.Contains("t.me/", StringComparison.OrdinalIgnoreCase);
}
