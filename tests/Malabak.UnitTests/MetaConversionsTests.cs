using System.Net;
using System.Text.Json;
using FluentAssertions;
using Malabak.Api.Infrastructure.Marketing;
using Malabak.Api.Infrastructure.Platform;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>
/// Meta ads measurement: what leaves the platform (hashed contact only, the token never in a URL or an error), and when
/// (only with consent, only while switched on and set up).
/// </summary>
public sealed class MetaConversionsTests
{
    private const string _token = "test-capi-token-not-real";
    private const string _pixel = "1744295107419881";
    private readonly FakeClock _clock = new(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));
    private readonly Recorder _http = new();
    private readonly PlatformDbContext _db = new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly MetaEventQueue _queue = new();

    private MetaTracker Tracker(string token = _token)
    {
        var options = Options.Create(new MetaOptions { PixelId = _pixel, ConversionsApiToken = token });
        var platform = new PlatformService(_db, new NoAudit(), _clock);
        return new MetaTracker(_db, platform, new MetaConversionsClient(new HttpClient(_http), options), _queue, options, _clock);
    }

    private async Task SwitchOnAsync() =>
        await new PlatformService(_db, new NoAudit(), _clock).UpdateFlagAsync(FeatureFlagKeys.MetaConversions, true, Guid.NewGuid(), "test");

    /// <summary>The next queued event, or null when none arrives within a short wait.</summary>
    private async Task<MetaEvent?> NextQueuedAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await using var reader = _queue.ReadAllAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        try
        {
            return await reader.MoveNextAsync() ? reader.Current : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    [Fact]
    public async Task ALead_IsQueuedWithTheNumberHashed_AndTheBrowserEventIdForDeduplicationAsync()
    {
        await SwitchOnAsync();

        await Tracker().TrackLeadAsync("+201012345678", "evt-123", "https://malabak.app/?utm=x", "1.2.3.4", "agent", CancellationToken.None);

        var e = await NextQueuedAsync();
        e.Should().NotBeNull();
        e!.EventName.Should().Be("Lead");
        e.EventId.Should().Be("evt-123");
        e.SourceUrl.Should().Be("https://malabak.app/", "the query string is dropped");
        e.HashedPhones.Should().Equal(MetaHashing.Phone("201012345678"));
        e.HashedPhones[0].Should().HaveLength(64).And.NotContain("1012345678");
    }

    [Fact]
    public async Task NothingIsQueued_WhileSwitchedOff_OrWithoutATokenAsync()
    {
        await Tracker().TrackLeadAsync("+201012345678", null, null, null, null, CancellationToken.None);
        (await NextQueuedAsync()).Should().BeNull();

        await SwitchOnAsync();
        await Tracker(token: "").TrackLeadAsync("+201012345678", null, null, null, null, CancellationToken.None);
        (await NextQueuedAsync()).Should().BeNull();
    }

    [Fact]
    public async Task TheTokenTravelsInTheBody_NeverTheUrl_AndAFailureNeverEchoesItAsync()
    {
        _http.Respond(HttpStatusCode.BadRequest, "{\"error\":{\"message\":\"Invalid OAuth access token " + _token + "\"}}");

        var error = await Tracker().DeliverAsync(
            new MetaEvent("Lead", "evt-1", _clock.UtcNow, "waitlist", null, [MetaHashing.Phone("+201012345678")], [], null, null, "TEST1"),
            CancellationToken.None);

        _http.Url!.ToString().Should().Be($"https://graph.facebook.com/v21.0/{_pixel}/events").And.NotContain(_token);
        using var body = JsonDocument.Parse(_http.Body!);
        body.RootElement.GetProperty("access_token").GetString().Should().Be(_token);
        body.RootElement.GetProperty("test_event_code").GetString().Should().Be("TEST1");
        var data = body.RootElement.GetProperty("data")[0];
        data.GetProperty("action_source").GetString().Should().Be("website");
        data.GetProperty("user_data").GetProperty("ph")[0].GetString().Should().HaveLength(64);

        error.Should().StartWith("400:").And.NotContain(_token);
        var record = await _db.MetaEvents.SingleAsync();
        record.Status.Should().Be(MetaEventStatus.Failed);
        record.Error.Should().NotContain(_token);
        record.IsTest.Should().BeTrue();
    }

    [Fact]
    public async Task TheAdminTest_NeedsATestCode_AndShowsInTheStatusWithoutCountingAsync()
    {
        (await Tracker().SendTestAsync(null, CancellationToken.None)).Error.Should().Be("TEST_CODE_REQUIRED");

        var sent = await Tracker().SendTestAsync("TEST42", CancellationToken.None);
        sent.Sent.Should().BeTrue();
        await Tracker().DeliverAsync(new MetaEvent("Lead", "evt-2", _clock.UtcNow, "waitlist", null, [], [], null, null, null), CancellationToken.None);

        var status = await Tracker().StatusAsync(CancellationToken.None);
        status.PixelId.Should().Be(_pixel);
        status.ConversionsApiConfigured.Should().BeTrue();
        status.ConversionsApiEnabled.Should().BeFalse();
        status.Sent24h.Should().Be(1, "test events are not counted");
        status.Recent.Should().HaveCount(2);
        JsonSerializer.Serialize(status).Should().NotContain(_token);
    }

    private sealed class Recorder : HttpMessageHandler
    {
        private HttpStatusCode _status = HttpStatusCode.OK;
        private string _response = """{"events_received":1}""";

        public Uri? Url { get; private set; }
        public string? Body { get; private set; }

        public void Respond(HttpStatusCode status, string body)
        {
            _status = status;
            _response = body;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(_status) { Content = new StringContent(_response) };
        }
    }

    private sealed class NoAudit : IAuditLog
    {
        public Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
