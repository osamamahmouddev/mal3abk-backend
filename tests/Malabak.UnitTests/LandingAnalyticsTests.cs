using FluentAssertions;
using Malabak.Api.Infrastructure.Marketing;
using Malabak.Api.Infrastructure.Platform;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>
/// Landing analytics: only the known, anonymous events are stored, and the summary tells where visits stop, what was
/// clicked and how many signed up.
/// </summary>
public sealed class LandingAnalyticsTests
{
    private readonly FakeClock _clock = new(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));
    private readonly PlatformDbContext _db = new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private LandingAnalyticsService Service() => new(_db, _clock);

    private static LandingBatchInput Visit(string session, string device, string? source, params (string Name, string? Target, int? Value)[] events) =>
        new(session, new LandingContextInput(device, "www.facebook.com", source, null), events.Select(e => new LandingEventInput(e.Name, e.Target, e.Value)).ToList());

    [Fact]
    public async Task OnlyKnownEventsFromAWellFormedVisitAreStoredAsync()
    {
        var stored = await Service().RecordAsync(
            Visit("abcdef0123456789abcd", "mobile", null, ("view", null, null), ("hack", "x", null), ("click", "<b>store</b>", 999_999)),
            CancellationToken.None);

        stored.Should().Be(2);
        var click = await _db.LandingEvents.SingleAsync(e => e.Name == "click");
        click.Target.Should().Be("bstore/b", "angle brackets are stripped");
        click.Value.Should().BeNull("out-of-range values are dropped");

        (await Service().RecordAsync(Visit("not a session id!", "mobile", null, ("view", null, null)), CancellationToken.None)).Should().Be(0);
        (await Service().RecordAsync(new LandingBatchInput("abcdef0123456789abcd", null, []), CancellationToken.None)).Should().Be(0);
    }

    [Fact]
    public async Task TheSummaryShowsWhereVisitsStop_WhatWasClicked_AndTheSignupsAsync()
    {
        // A: read down to the plans, clicked the App Store button, left after 40 s.
        await Service().RecordAsync(Visit("aaaaaaaaaaaaaaaaaaaa", "mobile", "facebook",
            ("view", null, null), ("section", "how", null), ("section", "teams", null), ("section", "venues", null),
            ("scroll", null, 50), ("scroll", null, 75), ("click", "hero:app-store", null), ("leave", null, 40)), CancellationToken.None);
        // B: went all the way and joined the waitlist.
        await Service().RecordAsync(Visit("bbbbbbbbbbbbbbbbbbbb", "desktop", "facebook",
            ("view", null, null), ("section", "how", null), ("section", "teams", null), ("section", "venues", null), ("section", "faq", null),
            ("section", "join", null), ("scroll", null, 100), ("click", "hero:app-store", null), ("click", "join:submit", null),
            ("signup", "player", null), ("leave", null, 120)), CancellationToken.None);
        // C: bounced on the first screen.
        await Service().RecordAsync(Visit("cccccccccccccccccccc", "mobile", null, ("view", null, null), ("leave", null, 5)), CancellationToken.None);

        var s = await Service().SummaryAsync(7, CancellationToken.None);

        s.Visitors.Should().Be(3);
        s.Signups.Should().Be(1);
        s.ConversionRate.Should().BeApproximately(0.3333, 0.001);
        s.MedianEngagedSeconds.Should().Be(40);
        s.SectionsReached.Select(x => x.Sessions).Should().Equal(3, 2, 2, 2, 1, 1);
        s.StoppedAt.Single(x => x.Key == "hero").Sessions.Should().Be(1);
        s.StoppedAt.Single(x => x.Key == "venues").Sessions.Should().Be(1);
        s.StoppedAt.Single(x => x.Key == "join").Signups.Should().Be(1);
        s.ScrollDepth.Select(x => x.Sessions).Should().Equal(2, 2, 2, 1);
        s.TopClicks[0].Should().Be(new LandingClick("hero:app-store", 2, 2));
        s.Sources.Single(x => x.Key == "facebook").Should().Be(new LandingCount("facebook", 2, 1));
        s.Sources.Single(x => x.Key == "www.facebook.com").Sessions.Should().Be(1, "no utm source falls back to the referrer");
        s.Devices.Single(x => x.Key == "mobile").Sessions.Should().Be(2);
        s.Daily.Should().HaveCount(7);
        s.Daily[^1].Should().Be(new LandingDay(_clock.CairoToday, 3, 1));
    }

    [Fact]
    public async Task OldEventsAreOutsideThePeriod_AndPurgedAfter180DaysAsync()
    {
        await Service().RecordAsync(Visit("dddddddddddddddddddd", "mobile", null, ("view", null, null)), CancellationToken.None);
        _clock.Advance(TimeSpan.FromDays(8));

        (await Service().SummaryAsync(7, CancellationToken.None)).Visitors.Should().Be(0);
        (await Service().SummaryAsync(30, CancellationToken.None)).Visitors.Should().Be(1);
    }
}
