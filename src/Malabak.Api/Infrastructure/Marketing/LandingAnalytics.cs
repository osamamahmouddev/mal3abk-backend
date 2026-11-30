using System.Text.RegularExpressions;
using Malabak.Api.Infrastructure.Platform;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure.Marketing;

/// <summary>
/// One anonymous behaviour event from the landing page. No personal data: no IP, no cookie, no account; the session id is
/// a random value the browser keeps only until the tab closes. Kept 180 days.
/// </summary>
public sealed class LandingEvent
{
    public Guid Id { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Target { get; set; }
    public int? Value { get; set; }
    public string Device { get; set; } = string.Empty;
    public string? ReferrerHost { get; set; }
    public string? UtmSource { get; set; }
    public string? UtmCampaign { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>What the landing page may report. Anything else is dropped, so the table only ever holds these.</summary>
public static class LandingEventNames
{
    public const string View = "view";
    public const string Section = "section";
    public const string Scroll = "scroll";
    public const string Click = "click";
    public const string Signup = "signup";
    public const string Leave = "leave";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { View, Section, Scroll, Click, Signup, Leave };

    /// <summary>The page's sections, top to bottom: the funnel shows how many visitors reached each.</summary>
    public static readonly IReadOnlyList<string> Sections = ["hero", "how", "teams", "venues", "faq", "join"];
}

public sealed record LandingEventInput(string? Name, string? Target, int? Value);

public sealed record LandingContextInput(string? Device, string? ReferrerHost, string? UtmSource, string? UtmCampaign);

public sealed record LandingBatchInput(string? SessionId, LandingContextInput? Context, IReadOnlyList<LandingEventInput>? Events);

public sealed record LandingCount(string Key, int Sessions, int Signups);

public sealed record LandingClick(string Target, int Clicks, int Sessions);

public sealed record LandingDay(DateOnly Date, int Visitors, int Signups);

public sealed record LandingAnalyticsDto(
    int Days,
    int Visitors,
    int Signups,
    double ConversionRate,
    int MedianEngagedSeconds,
    IReadOnlyList<LandingCount> SectionsReached,
    IReadOnlyList<LandingCount> StoppedAt,
    IReadOnlyList<LandingCount> ScrollDepth,
    IReadOnlyList<LandingClick> TopClicks,
    IReadOnlyList<LandingCount> Sources,
    IReadOnlyList<LandingCount> Devices,
    IReadOnlyList<LandingDay> Daily);

/// <summary>
/// First-party analytics for the landing page: records anonymous events and answers "where do visitors stop, what do
/// they click, where do they come from, and how many sign up".
/// </summary>
public sealed partial class LandingAnalyticsService
{
    public const int MaxEventsPerBatch = 30;
    public const int MaxDays = 90;

    private readonly PlatformDbContext _db;
    private readonly IClock _clock;

    public LandingAnalyticsService(PlatformDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    /// <summary>Stores a batch from one visit; malformed input is dropped quietly (it is only ever analytics).</summary>
    public async Task<int> RecordAsync(LandingBatchInput batch, CancellationToken cancellationToken)
    {
        if (batch.SessionId is not { } session || !SessionShape().IsMatch(session) || batch.Events is not { Count: > 0 } events)
        {
            return 0;
        }

        var context = batch.Context;
        var device = context?.Device is "mobile" or "tablet" or "desktop" ? context.Device : "desktop";
        var referrer = Clean(context?.ReferrerHost, 80);
        var source = Clean(context?.UtmSource, 60);
        var campaign = Clean(context?.UtmCampaign, 60);
        var now = _clock.UtcNow;
        var stored = 0;
        foreach (var e in events.Take(MaxEventsPerBatch))
        {
            if (e.Name is null || !LandingEventNames.All.Contains(e.Name))
            {
                continue;
            }

            _db.LandingEvents.Add(new LandingEvent
            {
                Id = Guid.CreateVersion7(),
                SessionId = session,
                Name = e.Name,
                Target = Clean(e.Target, 60),
                Value = e.Value is >= 0 and <= 86_400 ? e.Value : null,
                Device = device,
                ReferrerHost = referrer,
                UtmSource = source,
                UtmCampaign = campaign,
                CreatedAtUtc = now,
            });
            stored++;
        }

        if (stored > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return stored;
    }

    public async Task<LandingAnalyticsDto> SummaryAsync(int days, CancellationToken cancellationToken)
    {
        days = Math.Clamp(days, 1, MaxDays);
        var from = _clock.UtcNow.AddDays(-days);
        var rows = await _db.LandingEvents.AsNoTracking()
            .Where(e => e.CreatedAtUtc >= from)
            .Select(e => new { e.SessionId, e.Name, e.Target, e.Value, e.Device, e.ReferrerHost, e.UtmSource, e.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        var sessions = rows.GroupBy(r => r.SessionId).Select(g =>
        {
            var reached = g.Where(r => r.Name == LandingEventNames.Section && r.Target is not null).Select(r => r.Target!).ToHashSet(StringComparer.Ordinal);
            reached.Add("hero");
            var first = g.MinBy(r => r.CreatedAtUtc)!;
            return new Visit(
                reached,
                g.Any(r => r.Name == LandingEventNames.Signup),
                g.Where(r => r.Name == LandingEventNames.Scroll).Select(r => r.Value ?? 0).DefaultIfEmpty(0).Max(),
                g.Where(r => r.Name == LandingEventNames.Leave).Select(r => r.Value ?? 0).DefaultIfEmpty(0).Max(),
                first.Device,
                first.UtmSource ?? first.ReferrerHost ?? "direct",
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(first.CreatedAtUtc, _clock.CairoTimeZone)));
        }).ToList();

        var visitors = sessions.Count;
        var signups = sessions.Count(s => s.Signed);
        LandingCount Count(string key, Func<Visit, bool> match)
        {
            var hit = sessions.Where(s => match(s)).ToList();
            return new LandingCount(key, hit.Count, hit.Count(s => s.Signed));
        }

        var sectionsReached = LandingEventNames.Sections.Select(name => Count(name, s => s.Reached.Contains(name))).ToList();

        // Where a visit ended: the deepest section it reached.
        var stoppedAt = LandingEventNames.Sections.Select(name => Count(name, s =>
            LandingEventNames.Sections.Last(s.Reached.Contains) == name)).ToList();

        var scrollDepth = new[] { 25, 50, 75, 100 }.Select(p => Count($"{p}", s => s.MaxScroll >= p)).ToList();

        var clicks = rows.Where(r => r.Name == LandingEventNames.Click && r.Target is not null)
            .GroupBy(r => r.Target!)
            .Select(g => new LandingClick(g.Key, g.Count(), g.Select(r => r.SessionId).Distinct().Count()))
            .OrderByDescending(c => c.Sessions).ThenByDescending(c => c.Clicks)
            .Take(25)
            .ToList();

        var sources = sessions.GroupBy(s => s.Source)
            .Select(g => new LandingCount(g.Key, g.Count(), g.Count(s => s.Signed)))
            .OrderByDescending(c => c.Sessions).Take(10).ToList();

        var devices = sessions.GroupBy(s => s.Device)
            .Select(g => new LandingCount(g.Key, g.Count(), g.Count(s => s.Signed)))
            .OrderByDescending(c => c.Sessions).ToList();

        var today = _clock.CairoToday;
        var daily = Enumerable.Range(0, days).Select(i => today.AddDays(i - days + 1))
            .Select(d => new LandingDay(d, sessions.Count(s => s.Day == d), sessions.Count(s => s.Day == d && s.Signed)))
            .ToList();

        var engaged = sessions.Where(s => s.Engaged > 0).Select(s => s.Engaged).Order().ToList();
        return new LandingAnalyticsDto(
            days,
            visitors,
            signups,
            visitors == 0 ? 0 : Math.Round((double)signups / visitors, 4),
            engaged.Count == 0 ? 0 : engaged[engaged.Count / 2],
            sectionsReached,
            stoppedAt,
            scrollDepth,
            clicks,
            sources,
            devices,
            daily);
    }

    /// <summary>One visit (session) boiled down to what the summary needs.</summary>
    private sealed record Visit(
        IReadOnlySet<string> Reached, bool Signed, int MaxScroll, int Engaged, string Device, string Source, DateOnly Day);

    /// <summary>Plain text only, trimmed: a label, a host or a campaign name; never markup or control characters.</summary>
    private static string? Clean(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = new string(value.Where(c => !char.IsControl(c) && c is not '<' and not '>').ToArray()).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length > max ? text[..max] : text;
    }

    [GeneratedRegex("^[a-z0-9-]{16,40}$")]
    private static partial Regex SessionShape();
}

/// <summary>Landing analytics older than 180 days are removed by the nightly data retention.</summary>
public sealed class LandingEventRetention : IDataRetentionTask
{
    private readonly PlatformDbContext _db;

    public LandingEventRetention(PlatformDbContext db) => _db = db;

    public string Name => "platform.landing_events";

    public Task<int> PurgeAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var cutoff = nowUtc.AddDays(-180);
        return _db.LandingEvents.Where(e => e.CreatedAtUtc < cutoff).OrderBy(e => e.CreatedAtUtc).DeleteInBatchesAsync(cancellationToken);
    }
}
