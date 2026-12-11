using Malabak.Api.Infrastructure.Platform;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure.Feedback;

/// <summary>A player's rating of the app and, when they wrote one, what to improve.</summary>
public sealed class AppFeedbackEntry
{
    public const int MaxMessageLength = 1000;
    public const int MaxPlatformLength = 10;
    public const int MaxVersionLength = 20;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int Rating { get; set; }
    public string? Message { get; set; }
    public string Platform { get; set; } = string.Empty;
    public string? AppVersion { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed record SubmitAppFeedbackInput(int Rating, string? Message, string? Platform, string? AppVersion);

public sealed record AppFeedbackDto(Guid Id, Guid UserId, string UserName, int Rating, string? Message, string Platform, string? AppVersion, DateTime CreatedAtUtc);

public sealed record AppFeedbackSummary(double? Average, int Count, IReadOnlyList<int> Distribution, int WithMessage);

public sealed record AppFeedbackPage(AppFeedbackSummary Summary, IReadOnlyList<AppFeedbackDto> Items, int Page, int PageSize, int Total);

public static class AppFeedbackErrors
{
    public static readonly Error InvalidRating = Error.Validation("AppFeedback.InvalidRating", "Pick 1 to 5 stars.");
    public static readonly Error MessageTooLong = Error.Validation("AppFeedback.MessageTooLong", "Keep the suggestion to 1000 characters.");
}

/// <summary>
/// The in-app "how do you like Malabak?" answers. Happy players are sent to the store to rate there; the rest tell us
/// what to improve, which staff read here.
/// </summary>
public sealed class AppFeedbackService
{
    private static readonly HashSet<string> _platforms = new(StringComparer.OrdinalIgnoreCase) { "ios", "android", "web" };

    private readonly PlatformDbContext _dbContext;
    private readonly IUserAccountsContract _users;
    private readonly IClock _clock;

    public AppFeedbackService(PlatformDbContext dbContext, IUserAccountsContract users, IClock clock)
    {
        _dbContext = dbContext;
        _users = users;
        _clock = clock;
    }

    public async Task<Result> SubmitAsync(Guid userId, SubmitAppFeedbackInput input, CancellationToken cancellationToken = default)
    {
        if (input.Rating is < 1 or > 5)
        {
            return Result.Failure(AppFeedbackErrors.InvalidRating);
        }

        var message = string.IsNullOrWhiteSpace(input.Message) ? null : input.Message.Trim();
        if (message is { Length: > AppFeedbackEntry.MaxMessageLength })
        {
            return Result.Failure(AppFeedbackErrors.MessageTooLong);
        }

        var version = input.AppVersion?.Trim();
        _dbContext.AppFeedback.Add(new AppFeedbackEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Rating = input.Rating,
            Message = message,
            Platform = input.Platform is { } p && _platforms.Contains(p) ? p.ToLowerInvariant() : "unknown",
            AppVersion = string.IsNullOrEmpty(version) ? null : version[..Math.Min(version.Length, AppFeedbackEntry.MaxVersionLength)],
            CreatedAtUtc = _clock.UtcNow,
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<AppFeedbackPage> ListAsync(bool withMessageOnly, int? page, int? pageSize, CancellationToken cancellationToken = default)
    {
        var number = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? 25, 1, 100);
        var query = _dbContext.AppFeedback.AsNoTracking();
        if (withMessageOnly)
        {
            query = query.Where(f => f.Message != null);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(f => f.CreatedAtUtc).Skip((number - 1) * size).Take(size).ToListAsync(cancellationToken);
        var names = await _users.GetFullNamesAsync(rows.Select(r => r.UserId).Distinct().ToList(), cancellationToken);

        var counts = await _dbContext.AppFeedback.AsNoTracking()
            .GroupBy(f => f.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var distribution = Enumerable.Range(1, 5).Select(stars => counts.FirstOrDefault(c => c.Rating == stars)?.Count ?? 0).ToList();
        var all = distribution.Sum();
        var withMessage = await _dbContext.AppFeedback.CountAsync(f => f.Message != null, cancellationToken);
        var summary = new AppFeedbackSummary(
            all == 0 ? null : Math.Round(counts.Sum(c => c.Rating * c.Count) / (double)all, 1), all, distribution, withMessage);

        return new AppFeedbackPage(summary, rows.Select(r => new AppFeedbackDto(
            r.Id, r.UserId, names.GetValueOrDefault(r.UserId) ?? "—", r.Rating, r.Message, r.Platform, r.AppVersion, r.CreatedAtUtc)).ToList(),
            number, size, total);
    }
}

/// <summary>App feedback in the personal data export; removed with the account.</summary>
public sealed class AppFeedbackPersonalData : IPersonalDataContributor
{
    private readonly PlatformDbContext _dbContext;

    public AppFeedbackPersonalData(PlatformDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string Section => "appFeedback";

    public async Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await _dbContext.AppFeedback.AsNoTracking().Where(f => f.UserId == userId)
            .Select(f => new { f.Rating, f.Message, f.Platform, f.AppVersion, f.CreatedAtUtc })
            .ToListAsync(cancellationToken);

    public async Task EraseAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _dbContext.AppFeedback.RemoveRange(await _dbContext.AppFeedback.Where(f => f.UserId == userId).ToListAsync(cancellationToken));
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
