using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Identity.Application.Common;
using Malabak.Modules.Identity.Application.Sessions;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Matches.Application.InternalGames;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Notifications.Application;
using Malabak.Modules.Notifications.Application.Campaigns;
using Malabak.Modules.Notifications.Domain;
using Malabak.Modules.Notifications.Domain.Campaigns;
using Malabak.Modules.Notifications.Infrastructure;
using Malabak.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class NotificationCampaignIntegrationTests : IClassFixture<NotificationCampaignIntegrationTests.CampaignFactory>
{
    private readonly CampaignFactory _factory;
    public NotificationCampaignIntegrationTests(CampaignFactory factory) => _factory = factory;
    public sealed class CampaignFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Database:MigrateOnStartup", "true");
            builder.UseSetting("Hangfire:EnableDashboard", "false");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<IPushSender>();
                services.AddSingleton<IPushSender, DisabledPushSender>();
            });
        }
    }
    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("PUT", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/00000000-0000-0000-0000-000000000001?version=1")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/pause")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/messages")]
    [InlineData("PUT", "/00000000-0000-0000-0000-000000000001/messages/00000000-0000-0000-0000-000000000002")]
    [InlineData("DELETE", "/00000000-0000-0000-0000-000000000001/messages/00000000-0000-0000-0000-000000000002?version=1")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/send-now")]
    [InlineData("GET", "/00000000-0000-0000-0000-000000000001/runs")]
    public async Task CampaignEndpoint_Anonymous_IsUnauthorizedAsync(string method, string path)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/admin/notification-campaigns" + path);
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    [Fact]
    public async Task CampaignEndpoint_PlayerCannotManage_WhileAdminCanQueueIdempotentlyAsync()
    {
        var (_, player) = await SignInAsync(false);
        using (player)
        {
            (await player.GetAsync("/api/v1/admin/notification-campaigns")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "player-audience tokens are rejected by the admin API");
        }
        var (_, support) = await SignInAsync(true, UserRole.SupportAgent);
        using (support)
        {
            (await support.GetAsync("/api/v1/admin/notification-campaigns")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        var (_, admin) = await SignInAsync(true);
        using (admin)
        {
            var create = await admin.PostAsJsonAsync("/api/v1/admin/notification-campaigns", new CampaignInput("HTTP campaign", CampaignFrequency.Manual, 1140, 0, null, false));
            create.StatusCode.Should().Be(HttpStatusCode.OK, await create.Content.ReadAsStringAsync());
            var campaign = (await create.Content.ReadFromJsonAsync<CampaignDto>())!;
            var message = await admin.PostAsJsonAsync($"/api/v1/admin/notification-campaigns/{campaign.Id}/messages", new CampaignMessageInput("عنوان", "نص عام", null, null, CampaignDestination.Home, campaign.Version));
            message.EnsureSuccessStatusCode();
            campaign = (await message.Content.ReadFromJsonAsync<CampaignDto>())!;
            var send = new CampaignSendInput(Guid.NewGuid(), null, campaign.Version);
            var first = await admin.PostAsJsonAsync($"/api/v1/admin/notification-campaigns/{campaign.Id}/send-now", send);
            first.EnsureSuccessStatusCode();
            var second = await admin.PostAsJsonAsync($"/api/v1/admin/notification-campaigns/{campaign.Id}/send-now", send);
            second.EnsureSuccessStatusCode();
            (await first.Content.ReadFromJsonAsync<CampaignRunDto>())!.Id.Should().Be((await second.Content.ReadFromJsonAsync<CampaignRunDto>())!.Id);
            (await admin.DeleteAsync($"/api/v1/admin/notification-campaigns/{campaign.Id}?expectedVersion={campaign.Version}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
            var current = (await admin.GetFromJsonAsync<CampaignPage>("/api/v1/admin/notification-campaigns"))!.Items.Single(c => c.Id == campaign.Id);
            var deleteMessage = await admin.DeleteAsync($"/api/v1/admin/notification-campaigns/{current.Id}/messages/{current.Messages[0].Id}?expectedVersion={current.Version}");
            deleteMessage.EnsureSuccessStatusCode();
            current = (await deleteMessage.Content.ReadFromJsonAsync<CampaignDto>())!;
            (await admin.DeleteAsync($"/api/v1/admin/notification-campaigns/{current.Id}?expectedVersion={current.Version}")).EnsureSuccessStatusCode();
            using (var historyScope = _factory.Services.CreateScope())
                (await historyScope.ServiceProvider.GetRequiredService<CampaignService>().RunsAsync(current.Id, 1, CancellationToken.None)).Items.Should().ContainSingle();
            (await admin.GetFromJsonAsync<CampaignRunPage>($"/api/v1/admin/notification-campaigns/{current.Id}/runs"))!.Items.Should().ContainSingle();
        }
    }
    [Fact]
    public async Task Postgres_CompetingSchedulers_CommitOneRunAndOneMessageRotationAsync()
    {
        _ = _factory.Services;
        var options = Options(); var clock = _factory.Services.GetRequiredService<IClock>();
        var now = clock.UtcNow;
        var campaign = NotificationCampaign.Create(Guid.NewGuid(), now);
        campaign.SaveMessage(null, "One", "Public text", null, null, CampaignDestination.Home, now);
        campaign.Configure("Race", CampaignFrequency.Once, 0, 0, now.AddHours(1), true, now, clock.CairoTimeZone);
        await using (var seed = new NotificationsDbContext(options)) { seed.Campaigns.Add(campaign); await seed.SaveChangesAsync(); }
        await using var first = new NotificationsDbContext(options);
        await using var second = new NotificationsDbContext(options);
        var a = await first.Campaigns.Include(c => c.Messages).SingleAsync(c => c.Id == campaign.Id);
        var b = await second.Campaigns.Include(c => c.Messages).SingleAsync(c => c.Id == campaign.Id);
        foreach (var pair in new[] { (Db: first, Campaign: a), (Db: second, Campaign: b) })
        {
            pair.Db.CampaignRuns.Add(CampaignRun.Create(Guid.NewGuid(), pair.Campaign, pair.Campaign.PickMessage()!, now.AddHours(1), now.AddHours(2), false));
            pair.Campaign.RecordRun(now.AddHours(2), clock.CairoTimeZone, false);
        }
        await first.SaveChangesAsync();
        var saveLoser = async () => await second.SaveChangesAsync();
        await saveLoser.Should().ThrowAsync<DbUpdateException>();
        await using var read = new NotificationsDbContext(options);
        (await read.CampaignRuns.CountAsync(r => r.CampaignId == campaign.Id)).Should().Be(1);
        (await read.Campaigns.SingleAsync(c => c.Id == campaign.Id)).MessageSequence.Should().Be(1);
    }
    [Fact]
    public async Task Postgres_NewMessageChild_IsInsertedAndHiddenPushOnlyRecordPersistsAsync()
    {
        _ = _factory.Services;
        var clock = _factory.Services.GetRequiredService<IClock>(); var options = Options();
        var campaign = NotificationCampaign.Create(Guid.NewGuid(), clock.UtcNow);
        campaign.Configure("Child test", CampaignFrequency.Manual, 0, 0, null, false, clock.UtcNow, clock.CairoTimeZone);
        await using (var seed = new NotificationsDbContext(options)) { seed.Campaigns.Add(campaign); await seed.SaveChangesAsync(); }
        await using (var write = new NotificationsDbContext(options))
        {
            var c = await write.Campaigns.Include(c => c.Messages).SingleAsync(c => c.Id == campaign.Id);
            c.SaveMessage(null, "New", "Text", null, null, CampaignDestination.Home, clock.UtcNow);
            write.Notifications.Add(Notification.Create(Guid.NewGuid(), "marketing.campaign", NotificationCategory.Marketing, new Dictionary<string, string>(), null, Guid.NewGuid().ToString(), clock.UtcNow, null, false));
            await write.SaveChangesAsync();
        }
        await using var read = new NotificationsDbContext(options);
        (await read.Campaigns.Include(c => c.Messages).SingleAsync(c => c.Id == campaign.Id)).Messages.Should().ContainSingle();
        (await read.Notifications.AnyAsync(n => !n.InAppVisible)).Should().BeTrue();
    }
    [Fact]
    public async Task Postgres_WorkerPaginatesOptedInPlayersWithoutRepeatingRecipientsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var clock = services.GetRequiredService<IClock>();
        var identity = services.GetRequiredService<IdentityDbContext>();
        var db = services.GetRequiredService<NotificationsDbContext>();
        var recipients = Enumerable.Range(0, CampaignWorker.BatchSize + 5).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in recipients)
        {
            var phone = "+2010" + string.Concat(id.ToByteArray().Take(8).Select(b => (b % 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            identity.Users.Add(User.CreatePlayer(id, phone, "Batch player", clock.UtcNow));
            db.Preferences.Add(NotificationPreference.Create(id, NotificationCategory.Marketing, true, true, clock.UtcNow));
        }
        await identity.SaveChangesAsync();
        var campaign = NotificationCampaign.Create(Guid.NewGuid(), clock.UtcNow);
        campaign.Configure("Batch", CampaignFrequency.Manual, 0, 0, null, false, clock.UtcNow, clock.CairoTimeZone);
        campaign.SaveMessage(null, "Public title", "Public text", null, null, CampaignDestination.Home, clock.UtcNow);
        var run = CampaignRun.Create(Guid.NewGuid(), campaign, campaign.PickMessage()!, clock.UtcNow, clock.UtcNow, true);
        db.Campaigns.Add(campaign); db.CampaignRuns.Add(run); await db.SaveChangesAsync();
        var worker = services.GetRequiredService<CampaignWorker>();
        await worker.ProcessAsync(CancellationToken.None);
        run.CompletedAtUtc.Should().BeNull();
        for (var batch = 0; batch < 100 && run.CompletedAtUtc is null; batch++)
            await worker.ProcessAsync(CancellationToken.None);
        run.CompletedAtUtc.Should().NotBeNull();
        var delivered = await db.Outbox.Where(o => o.CampaignRunId == run.Id).Select(o => o.UserId).ToListAsync();
        delivered.Where(recipients.Contains).Should().BeEquivalentTo(recipients);
        delivered.Should().OnlyHaveUniqueItems();
    }
    [Fact]
    public async Task MobilePrivacyConsent_OptInQueuesWithoutPreferences_AndOptOutStopsQueuedPushAsync()
    {
        var (userId, client) = await SignInAsync(false);
        using (client)
        using (var scope = _factory.Services.CreateScope())
        {
            (await client.PostAsJsonAsync("/api/v1/me/consents", new { type = 4, granted = true })).EnsureSuccessStatusCode();
            (await client.GetFromJsonAsync<List<NotificationPreferenceDto>>("/api/v1/me/notification-preferences"))!.Single(p => p.Category == "Marketing").PushEnabled.Should().BeTrue();
            var services = scope.ServiceProvider;
            var clock = services.GetRequiredService<IClock>();
            var db = services.GetRequiredService<NotificationsDbContext>();
            (await db.Preferences.AnyAsync(p => p.UserId == userId)).Should().BeFalse();
            var campaign = NotificationCampaign.Create(Guid.NewGuid(), clock.UtcNow);
            campaign.Configure("Privacy flow", CampaignFrequency.Manual, 0, 0, null, false, clock.UtcNow, clock.CairoTimeZone);
            campaign.SaveMessage(null, "Public title", "Public body", null, null, CampaignDestination.Home, clock.UtcNow);
            var run = CampaignRun.Create(Guid.NewGuid(), campaign, campaign.PickMessage()!, clock.UtcNow, clock.UtcNow, true);
            db.Campaigns.Add(campaign); db.CampaignRuns.Add(run); await db.SaveChangesAsync();
            var worker = services.GetRequiredService<CampaignWorker>();
            for (var batch = 0; batch < 100 && run.CompletedAtUtc is null; batch++) await worker.ProcessAsync(CancellationToken.None);
            (await db.Outbox.AnyAsync(o => o.CampaignRunId == run.Id && o.UserId == userId)).Should().BeTrue();
            await services.GetRequiredService<DeviceTokenService>().RegisterAsync(userId, Guid.NewGuid(), "privacy-test-" + userId, DevicePlatform.Android, "ar");
            for (var batch = 0; batch < 100 && !await db.Notifications.AnyAsync(n => n.UserId == userId && n.CampaignRunId == run.Id); batch++)
                await services.GetRequiredService<NotificationDispatcher>().ProcessPendingAsync();
            var notification = await db.Notifications.SingleAsync(n => n.UserId == userId && n.CampaignRunId == run.Id);
            (await client.PostAsJsonAsync("/api/v1/me/consents", new { type = 4, granted = false })).EnsureSuccessStatusCode();
            (await client.GetFromJsonAsync<List<NotificationPreferenceDto>>("/api/v1/me/notification-preferences"))!.Single(p => p.Category == "Marketing").PushEnabled.Should().BeFalse();
            for (var batch = 0; batch < 100 && await db.PushDeliveries.AnyAsync(p => p.NotificationId == notification.Id && p.Status == PushStatus.Pending); batch++)
                await services.GetRequiredService<PushDispatcher>().ProcessDueAsync();
            (await db.PushDeliveries.SingleAsync(p => p.NotificationId == notification.Id)).Status.Should().Be(PushStatus.Failed);
            (await db.PushDeliveries.SingleAsync(p => p.NotificationId == notification.Id)).Error.Should().Be("campaign_stopped_or_opted_out");
        }
    }
    [Fact]
    public async Task TeamAndInternalGame_HttpLifecycle_LoadsDetailsAndPositionsWithoutExposingPrivateRosterAsync()
    {
        var actors = new List<(Guid Id, HttpClient Client)>();
        try
        {
            for (var i = 0; i < 11; i++) actors.Add(await SignInAsync(false));
            var captain = actors[0];
            var createTeam = await captain.Client.PostAsJsonAsync("/api/v1/teams", new { name = "Regression " + Guid.NewGuid().ToString("N"), city = "Cairo", governorate = "Cairo", isPublic = false });
            createTeam.EnsureSuccessStatusCode();
            var team = (await createTeam.Content.ReadFromJsonAsync<TeamDetailDto>())!;
            for (var i = 1; i < 10; i++)
            {
                var join = await actors[i].Client.PostAsJsonAsync("/api/v1/teams/invitations/accept", new { inviteCode = team.InviteCode });
                join.EnsureSuccessStatusCode();
            }
            (await captain.Client.GetAsync($"/api/v1/teams/{team.Id}/profile")).EnsureSuccessStatusCode();
            var now = _factory.Services.GetRequiredService<IClock>().UtcNow;
            var create = await captain.Client.PostAsJsonAsync($"/api/v1/teams/{team.Id}/internal-games", new InternalGameInput("Regression game", "Cairo pitch", now.AddDays(1), now.AddHours(20), 60, 5));
            create.EnsureSuccessStatusCode();
            var game = (await create.Content.ReadFromJsonAsync<InternalGameDto>())!;
            for (var i = 0; i < 10; i++)
            {
                var attendance = await actors[i].Client.PutAsJsonAsync($"/api/v1/internal-games/{game.Id}/attendance/me", new InternalGameAttendanceRequest(game.Version, MatchAttendanceStatus.Going));
                attendance.EnsureSuccessStatusCode();
                game = (await attendance.Content.ReadFromJsonAsync<InternalGameDto>())!;
            }
            var allocations = actors.Take(10).Select((actor, i) => new InternalGameAssignment(actor.Id, i < 5 ? InternalGameSide.A : InternalGameSide.B, i % 5)).ToArray();
            var allocate = await captain.Client.PutAsJsonAsync($"/api/v1/internal-games/{game.Id}/squads", new InternalGameSquadsRequest(game.Version, allocations));
            allocate.EnsureSuccessStatusCode();
            game = (await allocate.Content.ReadFromJsonAsync<InternalGameDto>())!;
            var finalize = await captain.Client.PostAsJsonAsync($"/api/v1/internal-games/{game.Id}/finalize", new InternalGameActionRequest(game.Version));
            finalize.EnsureSuccessStatusCode();
            var details = await captain.Client.GetAsync($"/api/v1/internal-games/{game.Id}");
            details.StatusCode.Should().Be(HttpStatusCode.OK, await details.Content.ReadAsStringAsync());
            game = (await details.Content.ReadFromJsonAsync<InternalGameDto>())!;
            game.Status.Should().Be(InternalGameStatus.Finalized);
            game.Participants.Should().HaveCount(10).And.OnlyContain(p => p.PositionIndex != null);
            game.Participants.Single(p => p.PlayerId == actors[0].Id).PositionIndex.Should().Be(0);
            (await actors[10].Client.GetAsync($"/api/v1/internal-games/{game.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var withdraw = await actors[1].Client.PutAsJsonAsync($"/api/v1/internal-games/{game.Id}/attendance/me", new InternalGameAttendanceRequest(game.Version, MatchAttendanceStatus.NotGoing));
            withdraw.EnsureSuccessStatusCode();
            game = (await withdraw.Content.ReadFromJsonAsync<InternalGameDto>())!;
            game.Status.Should().Be(InternalGameStatus.Open);
            game.Participants.Single(p => p.PlayerId == actors[1].Id).PositionIndex.Should().BeNull();
        }
        finally { foreach (var actor in actors) actor.Client.Dispose(); }
    }

    private static DbContextOptions<NotificationsDbContext> Options() => new DbContextOptionsBuilder<NotificationsDbContext>()
        .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString, n => n.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema)).Options;
    private async Task<(Guid Id, HttpClient Client)> SignInAsync(bool admin, string? role = null)
    {
        var id = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var phone = "+2010" + string.Concat(id.ToByteArray().Take(8).Select(b => (b % 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var user = admin ? User.CreateStaff(id, id + "@example.test", phone, "test-only-hash", "Test admin", role ?? UserRole.Admin, clock.UtcNow)
            : User.CreatePlayer(id, phone, "Test player", clock.UtcNow);
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>(); db.Users.Add(user); await db.SaveChangesAsync();
        var session = await scope.ServiceProvider.GetRequiredService<SessionService>().StartAsync(user, admin);
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var token = admin ? tokens.GenerateAdminTokens(user, clock.UtcNow.AddHours(1), session).AccessToken : tokens.GenerateTokens(user, session).AccessToken;
        var client = _factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (id, client);
    }
}
