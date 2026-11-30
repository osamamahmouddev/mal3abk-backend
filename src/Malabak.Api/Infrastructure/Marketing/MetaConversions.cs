using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Malabak.Api.Infrastructure.Platform;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Malabak.Api.Infrastructure.Marketing;

/// <summary>
/// Meta (Facebook/Instagram ads) settings. The pixel id is public; the Conversions API token is a secret that only comes
/// from the environment (<c>Meta__ConversionsApiToken</c>), never from a file in git, and is never logged.
/// </summary>
public sealed class MetaOptions
{
    public const string SectionName = "Meta";

    public string PixelId { get; set; } = string.Empty;

    public string ConversionsApiToken { get; set; } = string.Empty;

    public string GraphApiVersion { get; set; } = "v21.0";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(PixelId) && !string.IsNullOrWhiteSpace(ConversionsApiToken);
}

/// <summary>One server event sent (or not) to Meta, kept 30 days for the admin page. Holds no personal data.</summary>
public sealed class MetaEventRecord
{
    public Guid Id { get; set; }
    public string EventName { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Error { get; set; }
    public bool IsTest { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public static class MetaEventStatus
{
    public const string Sent = "sent";
    public const string Failed = "failed";
}

/// <summary>
/// An event ready for Meta. Phone numbers and emails are already SHA-256 hashed (Meta's matching format), so nothing
/// readable about the person is kept in memory, in the queue or in the database.
/// </summary>
public sealed record MetaEvent(
    string EventName,
    string EventId,
    DateTime OccurredAtUtc,
    string Source,
    string? SourceUrl,
    IReadOnlyList<string> HashedPhones,
    IReadOnlyList<string> HashedEmails,
    string? ClientIp,
    string? UserAgent,
    string? TestEventCode);

public static class MetaHashing
{
    /// <summary>Meta wants phone numbers as digits with the country code (no + or spaces), lower-cased and SHA-256 hex.</summary>
    public static string Phone(string e164) => Sha256(new string(e164.Where(char.IsDigit).ToArray()));

    public static string Email(string email) => Sha256(email.Trim().ToLowerInvariant());

    private static string Sha256(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}

/// <summary>Posts events to the Conversions API. The token goes in the request body (never the URL) so it is not logged.</summary>
public sealed class MetaConversionsClient
{
    private static readonly JsonSerializerOptions _json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly HttpClient _http;
    private readonly IOptions<MetaOptions> _options;

    public MetaConversionsClient(HttpClient http, IOptions<MetaOptions> options)
    {
        _http = http;
        _options = options;
    }

    /// <summary>Null when Meta accepted the event, otherwise a short reason safe to show (the token is never in it).</summary>
    public async Task<string?> SendAsync(MetaEvent e, CancellationToken cancellationToken)
    {
        var options = _options.Value;
        if (!options.IsConfigured)
        {
            return "Conversions API token is not configured.";
        }

        var body = new Dictionary<string, object?>
        {
            ["data"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["event_name"] = e.EventName,
                    ["event_time"] = new DateTimeOffset(e.OccurredAtUtc, TimeSpan.Zero).ToUnixTimeSeconds(),
                    ["event_id"] = e.EventId,
                    ["action_source"] = "website",
                    ["event_source_url"] = e.SourceUrl,
                    ["user_data"] = new Dictionary<string, object?>
                    {
                        ["ph"] = e.HashedPhones.Count > 0 ? e.HashedPhones : null,
                        ["em"] = e.HashedEmails.Count > 0 ? e.HashedEmails : null,
                        ["client_ip_address"] = e.ClientIp,
                        ["client_user_agent"] = e.UserAgent,
                    },
                },
            },
            ["test_event_code"] = string.IsNullOrWhiteSpace(e.TestEventCode) ? null : e.TestEventCode,
            ["access_token"] = options.ConversionsApiToken,
        };

        try
        {
            using var response = await _http.PostAsJsonAsync(
                $"https://graph.facebook.com/{options.GraphApiVersion}/{Uri.EscapeDataString(options.PixelId)}/events", body, _json, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return null;
            }

            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            return Scrub($"{(int)response.StatusCode}: {MetaErrorMessage(text)}", options.ConversionsApiToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Scrub(ex.GetType().Name, options.ConversionsApiToken);
        }
    }

    private static string MetaErrorMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.GetProperty("error").GetProperty("message").GetString() ?? "error";
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "unexpected response";
        }
    }

    private static string Scrub(string message, string token)
    {
        var clean = string.IsNullOrEmpty(token) ? message : message.Replace(token, "***", StringComparison.Ordinal);
        return clean.Length > 300 ? clean[..300] : clean;
    }
}

/// <summary>
/// In-memory queue between a request and the sender, so a sign-up never waits on Meta. Bounded: if Meta is slow the
/// newest events are dropped rather than holding memory (losing an ad-measurement event is harmless).
/// </summary>
public sealed class MetaEventQueue
{
    private readonly Channel<MetaEvent> _channel = Channel.CreateBounded<MetaEvent>(
        new BoundedChannelOptions(1_000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public bool TryEnqueue(MetaEvent e) => _channel.Writer.TryWrite(e);

    public IAsyncEnumerable<MetaEvent> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>Sends queued events one by one and records each outcome for the admin page.</summary>
public sealed class MetaEventSender : BackgroundService
{
    private readonly MetaEventQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<MetaEventSender> _logger;

    public MetaEventSender(MetaEventQueue queue, IServiceScopeFactory scopes, ILogger<MetaEventSender> logger)
    {
        _queue = queue;
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var e in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MetaTracker>().DeliverAsync(e, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not deliver Meta event {EventName}", e.EventName);
            }
        }
    }
}

/// <summary>What the admin page shows about the Meta integration.</summary>
public sealed record MetaStatusDto(
    string PixelId,
    bool ConversionsApiConfigured,
    bool ConversionsApiEnabled,
    string TestEventCode,
    int Sent24h,
    int Failed24h,
    int Sent7d,
    int Failed7d,
    DateTime? LastSentAtUtc,
    IReadOnlyList<MetaEventRecordDto> Recent);

public sealed record MetaEventRecordDto(Guid Id, string EventName, string Source, string Status, string? Error, bool IsTest, DateTime CreatedAtUtc);

public sealed record MetaTestResultDto(bool Sent, string? Error);

/// <summary>
/// Records marketing events for Meta: a <c>Lead</c> when someone joins the waitlist (only with their consent), and test
/// events from the admin page. Server events share their id with the browser pixel so Meta counts each one once.
/// </summary>
public sealed class MetaTracker
{
    public const string LeadEvent = "Lead";
    public const string TestEvent = "PageView";

    private readonly PlatformDbContext _db;
    private readonly PlatformService _platform;
    private readonly MetaConversionsClient _client;
    private readonly MetaEventQueue _queue;
    private readonly IOptions<MetaOptions> _options;
    private readonly IClock _clock;

    public MetaTracker(
        PlatformDbContext db, PlatformService platform, MetaConversionsClient client, MetaEventQueue queue, IOptions<MetaOptions> options, IClock clock)
    {
        _db = db;
        _platform = platform;
        _client = client;
        _queue = queue;
        _options = options;
        _clock = clock;
    }

    /// <summary>Queues a Lead for a waitlist sign-up. Does nothing unless the visitor agreed and the integration is on.</summary>
    public async Task TrackLeadAsync(
        string normalizedPhone, string? eventId, string? sourceUrl, string? clientIp, string? userAgent, CancellationToken cancellationToken)
    {
        if (!_options.Value.IsConfigured || !await _platform.IsEnabledAsync(FeatureFlagKeys.MetaConversions, cancellationToken))
        {
            return;
        }

        _queue.TryEnqueue(new MetaEvent(
            LeadEvent,
            CleanEventId(eventId),
            _clock.UtcNow,
            "waitlist",
            CleanUrl(sourceUrl),
            [MetaHashing.Phone(normalizedPhone)],
            [],
            clientIp,
            userAgent,
            NullIfEmpty(await _platform.GetStringAsync(PlatformSettingKeys.MetaTestEventCode, cancellationToken))));
    }

    /// <summary>Sends one event now and records the outcome.</summary>
    public async Task<string?> DeliverAsync(MetaEvent e, CancellationToken cancellationToken)
    {
        var error = await _client.SendAsync(e, cancellationToken);
        _db.MetaEvents.Add(new MetaEventRecord
        {
            Id = Guid.CreateVersion7(),
            EventName = e.EventName,
            EventId = e.EventId,
            Source = e.Source,
            Status = error is null ? MetaEventStatus.Sent : MetaEventStatus.Failed,
            Error = error,
            IsTest = e.TestEventCode is not null,
            CreatedAtUtc = _clock.UtcNow,
        });
        await _db.SaveChangesAsync(cancellationToken);
        return error;
    }

    /// <summary>A test event from the admin page, sent right away so the result shows at once.</summary>
    public async Task<MetaTestResultDto> SendTestAsync(string? testEventCode, CancellationToken cancellationToken)
    {
        var code = NullIfEmpty(testEventCode) ?? NullIfEmpty(await _platform.GetStringAsync(PlatformSettingKeys.MetaTestEventCode, cancellationToken));
        if (code is null)
        {
            return new MetaTestResultDto(false, "TEST_CODE_REQUIRED");
        }

        var error = await DeliverAsync(
            new MetaEvent(TestEvent, $"test-{Guid.NewGuid():N}", _clock.UtcNow, "admin_test", null, [], [], null, "Malabak admin test", code),
            cancellationToken);
        return new MetaTestResultDto(error is null, error);
    }

    public async Task<MetaStatusDto> StatusAsync(CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var weekAgo = now.AddDays(-7);
        var dayAgo = now.AddDays(-1);
        var week = await _db.MetaEvents.AsNoTracking()
            .Where(e => e.CreatedAtUtc >= weekAgo && !e.IsTest)
            .Select(e => new { e.Status, e.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        var recent = await _db.MetaEvents.AsNoTracking()
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(20)
            .Select(e => new MetaEventRecordDto(e.Id, e.EventName, e.Source, e.Status, e.Error, e.IsTest, e.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        var options = _options.Value;
        return new MetaStatusDto(
            options.PixelId,
            options.IsConfigured,
            await _platform.IsEnabledAsync(FeatureFlagKeys.MetaConversions, cancellationToken),
            await _platform.GetStringAsync(PlatformSettingKeys.MetaTestEventCode, cancellationToken),
            week.Count(e => e.CreatedAtUtc >= dayAgo && e.Status == MetaEventStatus.Sent),
            week.Count(e => e.CreatedAtUtc >= dayAgo && e.Status == MetaEventStatus.Failed),
            week.Count(e => e.Status == MetaEventStatus.Sent),
            week.Count(e => e.Status == MetaEventStatus.Failed),
            week.Where(e => e.Status == MetaEventStatus.Sent).Select(e => (DateTime?)e.CreatedAtUtc).Max(),
            recent);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The browser's id for the same event (so Meta merges the two), or a new one; limited to a safe shape.</summary>
    private static string CleanEventId(string? eventId) =>
        eventId is { Length: > 0 and <= 64 } && eventId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? eventId : Guid.NewGuid().ToString("N");

    private static string? CleanUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && url!.Length <= 500
            ? uri.GetLeftPart(UriPartial.Path)
            : null;
}

/// <summary>Meta event records older than 30 days are removed by the nightly data retention.</summary>
public sealed class MetaEventRetention : IDataRetentionTask
{
    private readonly PlatformDbContext _db;

    public MetaEventRetention(PlatformDbContext db) => _db = db;

    public string Name => "platform.meta_events";

    public Task<int> PurgeAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var cutoff = nowUtc.AddDays(-30);
        return _db.MetaEvents.Where(e => e.CreatedAtUtc < cutoff).OrderBy(e => e.CreatedAtUtc).DeleteInBatchesAsync(cancellationToken);
    }
}
