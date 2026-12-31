using FluentAssertions;
using Malabak.Modules.Notifications.Application;
using Malabak.Modules.Notifications.Application.Campaigns;
using Malabak.Modules.Notifications.Domain;
using Malabak.Modules.Notifications.Domain.Campaigns;
using Malabak.Modules.Notifications.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Malabak.UnitTests;

public sealed class NotificationCampaignTests : IDisposable
{
    private readonly NotificationsDbContext _db = new(new DbContextOptionsBuilder<NotificationsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc));
    private readonly Accounts _accounts = new();
    public void Dispose() => _db.Dispose();
    private CampaignService Service => new(_db, _clock);
    private CampaignWorker Worker => new(_db, _accounts, _clock);
    private async Task<CampaignDto> CreateAsync()
    {
        var created = await Service.SaveAsync(null, new("Daily", CampaignFrequency.Daily, 1140, 3, null, false), CancellationToken.None);
        return (await Service.MessageAsync(created.Value.Id, null, new("Title", "Body {literal}", "English", "Public body", CampaignDestination.Teams, created.Value.Version), CancellationToken.None)).Value;
    }
    private async Task<Guid> OptInAsync(bool inApp = true, bool push = true)
    {
        var id = Guid.NewGuid(); _accounts.Active.Add(id); _accounts.Known.Add(id);
        _db.Preferences.Add(NotificationPreference.Create(id, NotificationCategory.Marketing, inApp, push, _clock.UtcNow));
        await _db.SaveChangesAsync();
        return id;
    }
    private async Task<CampaignRunDto> SendAsync(CampaignDto c) => (await Service.SendNowAsync(c.Id, new(Guid.NewGuid(), c.Messages[0].Id, c.Version), CancellationToken.None)).Value;

    [Fact]
    public void Schedule_Daily_UsesCairoWallClockInSummerAndWinter()
    {
        var zone = _clock.CairoTimeZone;
        CampaignSchedule.Next(CampaignFrequency.Daily, 1140, 0, null, new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc), zone)
            .Should().Be(new DateTime(2026, 12, 30, 17, 0, 0, DateTimeKind.Utc));
        CampaignSchedule.Next(CampaignFrequency.Daily, 1140, 0, null, new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc), zone)
            .Should().Be(new DateTime(2026, 7, 1, 16, 0, 0, DateTimeKind.Utc));
    }
    [Fact]
    public void Schedule_DstGapAndAmbiguity_AreResolvedOnce()
    {
        var zone = _clock.CairoTimeZone;
        var gapDay = new DateOnly(2026, 4, 24);
        var midnight = CampaignSchedule.DayStartUtc(gapDay, zone);
        TimeZoneInfo.ConvertTimeFromUtc(midnight, zone).Hour.Should().Be(1);
        var next = CampaignSchedule.Next(CampaignFrequency.Daily, 30, 0, null, midnight.AddHours(-4), zone);
        next.Should().Be(midnight);
        var repeat = CampaignSchedule.Next(CampaignFrequency.Daily, 23 * 60 + 30, 0, null, new DateTime(2026, 10, 29, 18, 0, 0, DateTimeKind.Utc), zone);
        repeat.Should().Be(new DateTime(2026, 10, 29, 21, 30, 0, DateTimeKind.Utc));
        CampaignSchedule.Next(CampaignFrequency.Daily, 23 * 60 + 30, 0, null, repeat!.Value, zone).Should().BeAfter(repeat.Value.AddHours(20));
    }
    [Fact]
    public void Schedule_WeeklyOnceAndManual_AreBounded()
    {
        CampaignSchedule.Next(CampaignFrequency.Weekly, 1140, 5, null, _clock.UtcNow, _clock.CairoTimeZone)
            .Should().Be(new DateTime(2027, 1, 1, 17, 0, 0, DateTimeKind.Utc));
        CampaignSchedule.Next(CampaignFrequency.Manual, 0, 0, null, _clock.UtcNow, _clock.CairoTimeZone).Should().BeNull();
        CampaignSchedule.Next(CampaignFrequency.Once, 0, 0, _clock.UtcNow, _clock.UtcNow, _clock.CairoTimeZone).Should().BeNull();
    }
    [Fact]
    public async Task ManualSend_RetryUsesSameRun_AndDoesNotReplayAsync()
    {
        var c = await CreateAsync(); var request = new CampaignSendInput(Guid.NewGuid(), null, c.Version);
        var first = await Service.SendNowAsync(c.Id, request, CancellationToken.None);
        var second = await Service.SendNowAsync(c.Id, request, CancellationToken.None);
        second.Value.Id.Should().Be(first.Value.Id);
        (await _db.CampaignRuns.CountAsync()).Should().Be(1);
    }
    [Fact]
    public async Task Worker_OnlyOptedInActivePlayers_AreQueuedAsync()
    {
        var c = await CreateAsync(); var eligible = await OptInAsync(); var inactive = await OptInAsync();
        _accounts.Active.Remove(inactive); _accounts.Active.Add(Guid.NewGuid());
        await SendAsync(c); await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.ToListAsync()).Should().ContainSingle(x => x.UserId == eligible);
        var run = await _db.CampaignRuns.SingleAsync(); run.Queued.Should().Be(1); run.Skipped.Should().Be(2);
        await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.CountAsync()).Should().Be(1);
    }
    [Fact]
    public async Task DailyCap_DifferentAutomaticCampaignsSendOnce_ManualCanSendExplicitlyAsync()
    {
        await OptInAsync();
        var a = await CreateAsync(); var b = await CreateAsync();
        foreach (var c in new[] { a, b })
            (await Service.SaveAsync(c.Id, new(c.Name, CampaignFrequency.Daily, 1140, 0, null, true, c.Version), CancellationToken.None)).IsSuccess.Should().BeTrue();
        _clock.AdvanceHours(6);
        await Worker.ScheduleAsync(CancellationToken.None); await Worker.ScheduleAsync(CancellationToken.None);
        await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.CountAsync()).Should().Be(1);
        var fresh = (await Service.ListAsync(1, CancellationToken.None)).Items.First(c => c.Id == a.Id);
        await SendAsync(fresh); await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.CountAsync()).Should().Be(2);
    }
    [Fact]
    public async Task AutomaticSend_YieldsToTransactionalAlertAsync()
    {
        var user = await OptInAsync(); var c = await CreateAsync();
        _db.Notifications.Add(Notification.Create(user, NotificationTypes.BookingConfirmed, NotificationCategory.Bookings, new Dictionary<string, string>(), null, "booking", _clock.UtcNow));
        await _db.SaveChangesAsync();
        await Service.SaveAsync(c.Id, new(c.Name, CampaignFrequency.Daily, 1140, 0, null, true, c.Version), CancellationToken.None);
        _clock.AdvanceHours(6); await Worker.ScheduleAsync(CancellationToken.None); await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.CountAsync()).Should().Be(0);
    }
    [Fact]
    public async Task EditingAndPausing_FenceQueuedDelivery_ButKeepSnapshotAsync()
    {
        await OptInAsync(); var c = await CreateAsync(); var run = await SendAsync(c);
        await Worker.ProcessAsync(CancellationToken.None);
        c = (await Service.ListAsync(1, CancellationToken.None)).Items.Single();
        await Service.ActionAsync(c.Id, c.Version, "pause", null, CancellationToken.None);
        await new NotificationDispatcher(_db, _clock, NullLogger<NotificationDispatcher>.Instance).ProcessPendingAsync();
        (await _db.Notifications.CountAsync()).Should().Be(0);
        var saved = await _db.CampaignRuns.SingleAsync(r => r.Id == run.Id);
        saved.BodyAr.Should().Be("Body {literal}");
        (await CampaignDeliveryGate.CanDeliverAsync(_db, run.Id, CancellationToken.None)).Should().BeFalse();
    }
    [Fact]
    public async Task PushOnlyMarketing_DoesNotAppearInInbox_AndUsesPublicCopyAsync()
    {
        var user = await OptInAsync(false, true); var c = await CreateAsync();
        await new DeviceTokenService(_db, _clock).RegisterAsync(user, Guid.NewGuid(), "test-device", DevicePlatform.Android, "en");
        await SendAsync(c); await Worker.ProcessAsync(CancellationToken.None);
        await new NotificationDispatcher(_db, _clock, NullLogger<NotificationDispatcher>.Instance, new DeviceTokenService(_db, _clock)).ProcessPendingAsync();
        var notification = await _db.Notifications.SingleAsync();
        notification.InAppVisible.Should().BeFalse();
        (await new UserNotificationService(_db, _clock).ListAsync(user, 1, 20, false)).TotalCount.Should().Be(0);
        var payload = PushDispatcher.BuildPayload(await _db.DeviceTokens.SingleAsync(), notification);
        payload.Title.Should().Be("English"); payload.Body.Should().Be("Public body"); payload.Data["deepLink"].Should().Be("malabak://teams");
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QueuedPush_IsStoppedWhenCampaignPausedOrUserOptsOutAsync(bool pause)
    {
        var user = await OptInAsync(); var c = await CreateAsync();
        var devices = new DeviceTokenService(_db, _clock);
        await devices.RegisterAsync(user, Guid.NewGuid(), "test-device", DevicePlatform.Android, "ar");
        await SendAsync(c); await Worker.ProcessAsync(CancellationToken.None);
        await new NotificationDispatcher(_db, _clock, NullLogger<NotificationDispatcher>.Instance, devices).ProcessPendingAsync();
        (await _db.PushDeliveries.CountAsync()).Should().Be(1);
        if (pause)
        {
            var current = (await Service.ListAsync(1, CancellationToken.None)).Items.Single();
            await Service.ActionAsync(c.Id, current.Version, "pause", null, CancellationToken.None);
        }
        else await new UserNotificationService(_db, _clock).UpdatePreferenceAsync(user, NotificationCategory.Marketing, true, false);
        var sender = new RecordingSender();
        await new PushDispatcher(_db, sender, new ActiveSessions(), _clock, NullLogger<PushDispatcher>.Instance).ProcessDueAsync();
        sender.Sent.Should().Be(0);
        (await _db.PushDeliveries.SingleAsync()).Status.Should().Be(PushStatus.Failed);
    }
    private sealed class RecordingSender : IPushSender
    {
        public int Sent { get; private set; }
        public Task<PushSendResult> SendAsync(PushPayload payload, CancellationToken cancellationToken = default)
        { Sent++; return Task.FromResult(PushSendResult.Ok); }
    }
    private sealed class ActiveSessions : ISessionActivityChecker
    {
        public Task<bool> IsActiveAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MobileMarketingConsent_WorksWithoutPreferences_AndWithdrawalStopsDeliveryAsync(bool beforeInbox)
    {
        var user = Guid.NewGuid(); _accounts.Active.Add(user); _accounts.Consents[user] = true;
        var c = await CreateAsync();
        var devices = new DeviceTokenService(_db, _clock);
        await devices.RegisterAsync(user, Guid.NewGuid(), "consent-device", DevicePlatform.Android, "ar");
        await SendAsync(c); await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.CountAsync()).Should().Be(1);
        if (beforeInbox) _accounts.Consents[user] = false;
        await new NotificationDispatcher(_db, _clock, NullLogger<NotificationDispatcher>.Instance, devices, _accounts).ProcessPendingAsync();
        if (beforeInbox)
        {
            (await _db.Notifications.CountAsync()).Should().Be(0);
            return;
        }
        (await _db.Notifications.CountAsync()).Should().Be(1);
        _accounts.Consents[user] = false;
        var sender = new RecordingSender();
        await new PushDispatcher(_db, sender, new ActiveSessions(), _clock, NullLogger<PushDispatcher>.Instance, _accounts).ProcessDueAsync();
        sender.Sent.Should().Be(0);
        (await _db.PushDeliveries.SingleAsync()).Status.Should().Be(PushStatus.Failed);
    }
    [Fact]
    public async Task WithdrawnConsent_OverridesExplicitMarketingPreferenceAsync()
    {
        var user = await OptInAsync(); _accounts.Consents[user] = false;
        var c = await CreateAsync(); await SendAsync(c); await Worker.ProcessAsync(CancellationToken.None);
        (await _db.Outbox.CountAsync()).Should().Be(0);
    }
    [Fact]
    public async Task Seed_RotatesMessagesAndNeverResurrectsDeletedCampaignAsync()
    {
        var seed = new DefaultCampaignSeeder(_db, _clock); await seed.SeedAsync(CancellationToken.None);
        var c = (await Service.ListAsync(1, CancellationToken.None)).Items.Single();
        c.Messages.Should().HaveCount(8); c.Enabled.Should().BeTrue();
        await Service.ActionAsync(c.Id, c.Version, "delete", null, CancellationToken.None);
        await seed.SeedAsync(CancellationToken.None);
        (await Service.ListAsync(1, CancellationToken.None)).Items.Should().BeEmpty();
    }
    [Fact]
    public async Task StaleEdit_AndInvalidCopy_AreRejectedAsync()
    {
        var c = await CreateAsync();
        (await Service.MessageAsync(c.Id, c.Messages[0].Id, new("Changed", "Text", null, null, CampaignDestination.Home, c.Version - 1), CancellationToken.None)).Error.Should().Be(CampaignErrors.Stale);
        (await Service.MessageAsync(c.Id, null, new("", "", null, null, (CampaignDestination)99, c.Version), CancellationToken.None)).Error.Should().Be(CampaignErrors.Invalid);
    }
    private sealed class Accounts : IUserAccountsContract
    {
        public HashSet<Guid> Active { get; } = [];
        public HashSet<Guid> Known { get; } = [];
        public Dictionary<Guid, bool> Consents { get; } = [];
        public Task<IReadOnlyList<NotificationAudienceMember>> GetNotificationAudiencePageAsync(Guid? after, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationAudienceMember>>(Known.Union(Active).Where(id => !after.HasValue || id.CompareTo(after.Value) > 0)
                .OrderBy(id => id).Take(limit).Select(id => new NotificationAudienceMember(id, Active.Contains(id), Consents.TryGetValue(id, out var consent) ? consent : null)).ToList());
        public Task<bool?> GetMarketingConsentAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<bool?>(Consents.TryGetValue(userId, out var consent) ? consent : null);
        public string? NormalizePhone(string phoneNumber) => phoneNumber;
        public Task<bool> MatchesContactAsync(Guid userId, string? email, string? normalizedPhone, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyDictionary<Guid, string>> GetFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task GrantRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendStaffInvitationAsync(string? email, string? normalizedPhone, string venueName, string role, string rawToken, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
