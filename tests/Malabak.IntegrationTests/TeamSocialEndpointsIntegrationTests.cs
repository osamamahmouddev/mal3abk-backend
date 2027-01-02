using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Malabak.Api.Infrastructure.Media;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Identity.Application.Common;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Infrastructure;
using Malabak.Modules.Teams.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class TeamSocialEndpointsIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TeamSocialEndpointsIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TeamMember_CanFollowListAndUnfollowTeamAsync()
    {
        var options = new DbContextOptionsBuilder<TeamsDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TeamsDbContext.Schema))
            .Options;
        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema))
            .Options;
        var matchesOptions = new DbContextOptionsBuilder<MatchesDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MatchesDbContext.Schema))
            .Options;

        await using (var db = new TeamsDbContext(options)) await db.Database.MigrateAsync();
        await using (var db = new IdentityDbContext(identityOptions)) await db.Database.MigrateAsync();
        await using (var db = new MatchesDbContext(matchesOptions)) await db.Database.MigrateAsync();

        var marker = Guid.NewGuid().ToString("N");
        var nowUtc = DateTime.UtcNow;
        var player = User.CreatePlayer(Guid.NewGuid(), $"+2010{Random.Shared.Next(10000000, 99999999)}", "Team social player", nowUtc);
        var source = Team.Create(Guid.NewGuid(), $"Source {marker}", $"source-{marker}", "Cairo", "Cairo", player.Id,
            new TeamInviteCodeGenerator().GenerateCode(), nowUtc).Value;
        var target = Team.Create(Guid.NewGuid(), $"Target {marker}", $"target-{marker}", "Cairo", "Cairo", Guid.NewGuid(),
            new TeamInviteCodeGenerator().GenerateCode(), nowUtc).Value;
        var secondSource = Team.Create(Guid.NewGuid(), $"Second source {marker}", $"second-source-{marker}", "Cairo", "Cairo", Guid.NewGuid(),
            new TeamInviteCodeGenerator().GenerateCode(), nowUtc).Value;

        await using (var db = new TeamsDbContext(options))
        {
            db.Teams.AddRange(source, target, secondSource);
            db.TeamMembers.Add(TeamMember.Create(source.Id, player.Id, TeamRole.Captain, nowUtc));
            db.TeamMembers.Add(TeamMember.Create(secondSource.Id, player.Id, TeamRole.Member, nowUtc));
            await db.SaveChangesAsync();
        }

        var sessionId = Guid.NewGuid();
        await using (var db = new IdentityDbContext(identityOptions))
        {
            db.Users.Add(player);
            db.UserSessions.Add(UserSession.Create(sessionId, player.Id, "127.0.0.1", "Team social integration test", nowUtc));
            await db.SaveChangesAsync();
        }

        var tokenService = _factory.Services.GetRequiredService<ITokenService>();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenService.GenerateTokens(player, sessionId).AccessToken);

        var followResponse = await client.PostAsync($"/api/v1/teams/{target.Id}/follow", null);
        followResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var duplicateFollowResponse = await client.PostAsync($"/api/v1/teams/{target.Id}/follow", null);
        duplicateFollowResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var listResponse = await client.GetAsync("/api/v1/me/teams/following");
        var listBody = await listResponse.Content.ReadAsStringAsync();
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK, listBody);
        listBody.Should().Contain(target.Name).And.Contain("\"matchesAgainst\":0");

        var followersResponse = await client.GetAsync($"/api/v1/teams/{target.Id}/followers");
        var followersBody = await followersResponse.Content.ReadAsStringAsync();
        followersResponse.StatusCode.Should().Be(HttpStatusCode.OK, followersBody);
        followersBody.Should().Contain(source.Name).And.Contain(secondSource.Name)
            .And.Contain("\"totalCount\":2");

        var profileResponse = await client.GetAsync($"/api/v1/teams/{target.Id}/profile");
        var profileBody = await profileResponse.Content.ReadAsStringAsync();
        profileResponse.StatusCode.Should().Be(HttpStatusCode.OK, profileBody);
        profileBody.Should().Contain("\"followerTeamCount\":2");

        var unfollowResponse = await client.DeleteAsync($"/api/v1/teams/{target.Id}/follow");
        unfollowResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var emptyListResponse = await client.GetAsync("/api/v1/me/teams/following");
        (await emptyListResponse.Content.ReadAsStringAsync()).Should().Contain("\"totalCount\":0");
        var emptyFollowersResponse = await client.GetAsync($"/api/v1/teams/{target.Id}/followers");
        (await emptyFollowersResponse.Content.ReadAsStringAsync()).Should().Contain("\"totalCount\":0");

        var refollowResponse = await client.PostAsync($"/api/v1/teams/{target.Id}/follow", null);
        refollowResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var refollowedListResponse = await client.GetAsync("/api/v1/me/teams/following");
        var refollowedListBody = await refollowedListResponse.Content.ReadAsStringAsync();
        refollowedListResponse.StatusCode.Should().Be(HttpStatusCode.OK, refollowedListBody);
        refollowedListBody.Should().Contain(target.Name).And.Contain("\"totalCount\":1");
    }

    [Fact]
    public async Task TeamCannotFollowItselfAsync()
    {
        var options = new DbContextOptionsBuilder<TeamsDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TeamsDbContext.Schema))
            .Options;
        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema))
            .Options;

        await using (var db = new TeamsDbContext(options)) await db.Database.MigrateAsync();
        await using (var db = new IdentityDbContext(identityOptions)) await db.Database.MigrateAsync();

        var nowUtc = DateTime.UtcNow;
        var player = User.CreatePlayer(Guid.NewGuid(), $"+2010{Random.Shared.Next(10000000, 99999999)}", "Team social player", nowUtc);
        var team = Team.Create(Guid.NewGuid(), $"Self follow {Guid.NewGuid():N}", $"self-follow-{Guid.NewGuid():N}", "Cairo", "Cairo", player.Id,
            new TeamInviteCodeGenerator().GenerateCode(), nowUtc).Value;
        await using (var db = new TeamsDbContext(options))
        {
            db.Teams.Add(team);
            db.TeamMembers.Add(TeamMember.Create(team.Id, player.Id, TeamRole.Captain, nowUtc));
            await db.SaveChangesAsync();
        }

        var sessionId = Guid.NewGuid();
        await using (var db = new IdentityDbContext(identityOptions))
        {
            db.Users.Add(player);
            db.UserSessions.Add(UserSession.Create(sessionId, player.Id, "127.0.0.1", "Team social integration test", nowUtc));
            await db.SaveChangesAsync();
        }

        var tokenService = _factory.Services.GetRequiredService<ITokenService>();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenService.GenerateTokens(player, sessionId).AccessToken);

        var response = await client.PostAsync($"/api/v1/teams/{team.Id}/follow", null);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TeamLeader_CanPublishAndReadStoryFromSignedMediaUrlAsync()
    {
        var teamsOptions = new DbContextOptionsBuilder<TeamsDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TeamsDbContext.Schema))
            .Options;
        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema))
            .Options;
        var mediaOptions = new DbContextOptionsBuilder<MediaDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MediaDbContext.Schema))
            .Options;

        await using (var db = new TeamsDbContext(teamsOptions)) await db.Database.MigrateAsync();
        await using (var db = new IdentityDbContext(identityOptions)) await db.Database.MigrateAsync();
        await using (var db = new MediaDbContext(mediaOptions)) await db.Database.MigrateAsync();

        var nowUtc = DateTime.UtcNow;
        var player = User.CreatePlayer(Guid.NewGuid(), $"+2010{Random.Shared.Next(10000000, 99999999)}", "Story leader", nowUtc);
        var team = Team.Create(Guid.NewGuid(), $"Story team {Guid.NewGuid():N}", $"story-{Guid.NewGuid():N}", "Cairo", "Cairo", player.Id,
            new TeamInviteCodeGenerator().GenerateCode(), nowUtc).Value;
        await using (var db = new TeamsDbContext(teamsOptions))
        {
            db.Teams.Add(team);
            db.TeamMembers.Add(TeamMember.Create(team.Id, player.Id, TeamRole.Captain, nowUtc));
            await db.SaveChangesAsync();
        }

        var sessionId = Guid.NewGuid();
        await using (var db = new IdentityDbContext(identityOptions))
        {
            db.Users.Add(player);
            db.UserSessions.Add(UserSession.Create(sessionId, player.Id, "127.0.0.1", "Team story integration test", nowUtc));
            await db.SaveChangesAsync();
        }

        var tokenService = _factory.Services.GetRequiredService<ITokenService>();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenService.GenerateTokens(player, sessionId).AccessToken);

        var ticketResponse = await client.PostAsJsonAsync("/api/v1/media/uploads", new { purpose = 6 });
        var ticketBody = await ticketResponse.Content.ReadAsStringAsync();
        ticketResponse.StatusCode.Should().Be(HttpStatusCode.OK, ticketBody);
        var ticket = await ticketResponse.Content.ReadFromJsonAsync<UploadTicket>();
        ticket.Should().NotBeNull();

        using var uploadContent = new ByteArrayContent(StoryImage());
        uploadContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        var uploadResponse = await client.PutAsync(ticket!.UploadUrl, uploadContent);
        var uploadBody = await uploadResponse.Content.ReadAsStringAsync();
        uploadResponse.StatusCode.Should().Be(HttpStatusCode.OK, uploadBody);

        var storyResponse = await client.PostAsJsonAsync($"/api/v1/teams/{team.Id:D}/stories", new { mediaId = ticket.MediaId });
        var storyBody = await storyResponse.Content.ReadAsStringAsync();
        storyResponse.StatusCode.Should().Be(HttpStatusCode.Created, storyBody);
        using var storyJson = JsonDocument.Parse(storyBody);
        var mediaUrl = storyJson.RootElement.GetProperty("mediaUrl").GetString();
        mediaUrl.Should().Contain("exp=").And.Contain("sig=");

        var mediaResponse = await client.GetAsync(mediaUrl!);
        mediaResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        mediaResponse.Content.Headers.ContentType?.MediaType.Should().Be("image/webp");

        var storyId = storyJson.RootElement.GetProperty("id").GetGuid();
        var activeStoriesResponse = await client.GetAsync("/api/v1/teams/stories/active");
        var activeStoriesBody = await activeStoriesResponse.Content.ReadAsStringAsync();
        activeStoriesResponse.StatusCode.Should().Be(HttpStatusCode.OK, activeStoriesBody);
        activeStoriesBody.Should().Contain(storyId.ToString("D"));
        activeStoriesBody.Should().Contain("exp=").And.Contain("sig=");

        var deleteResponse = await client.DeleteAsync($"/api/v1/teams/{team.Id:D}/stories/{storyId:D}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static byte[] StoryImage()
    {
        using var bitmap = new SKBitmap(320, 240);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.ForestGreen);
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

}
