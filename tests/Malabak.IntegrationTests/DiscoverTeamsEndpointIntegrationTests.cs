using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Identity.Application.Common;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class DiscoverTeamsEndpointIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public DiscoverTeamsEndpointIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AuthenticatedPlayer_CanDiscoverTeamsThroughApiEndpointAsync()
    {
        var options = new DbContextOptionsBuilder<TeamsDbContext>()
            .UseNpgsql(
                IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TeamsDbContext.Schema))
            .Options;
        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(
                IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema))
            .Options;
        var matchesOptions = new DbContextOptionsBuilder<MatchesDbContext>()
            .UseNpgsql(
                IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MatchesDbContext.Schema))
            .Options;

        await using (var migrationDb = new TeamsDbContext(options))
        {
            await migrationDb.Database.MigrateAsync();
        }
        await using (var migrationDb = new IdentityDbContext(identityOptions))
        {
            await migrationDb.Database.MigrateAsync();
        }
        await using (var migrationDb = new MatchesDbContext(matchesOptions))
        {
            await migrationDb.Database.MigrateAsync();
        }

        var marker = Guid.NewGuid().ToString("N");
        var team = Team.Create(
            Guid.NewGuid(),
            $"Discover endpoint {marker}",
            $"discover-endpoint-{marker}",
            "Cairo",
            "Cairo",
            Guid.NewGuid(),
            NewInviteCode(),
            DateTime.UtcNow).Value;

        await using (var seedDb = new TeamsDbContext(options))
        {
            seedDb.Teams.Add(team);
            await seedDb.SaveChangesAsync();
        }

        var player = User.CreatePlayer(Guid.NewGuid(), $"+2010{Random.Shared.Next(10000000, 99999999)}", "Discover test player", DateTime.UtcNow);
        var sessionId = Guid.NewGuid();
        await using (var identityDb = new IdentityDbContext(identityOptions))
        {
            identityDb.Users.Add(player);
            identityDb.UserSessions.Add(UserSession.Create(
                sessionId,
                player.Id,
                "127.0.0.1",
                "Discover endpoint integration test",
                DateTime.UtcNow));
            await identityDb.SaveChangesAsync();
        }

        var tokenService = _factory.Services.GetRequiredService<ITokenService>();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            tokenService.GenerateTokens(player, sessionId).AccessToken);

        using var response = await client.GetAsync($"/api/v1/teams?search={Uri.EscapeDataString(team.Name)}");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        body.Should().Contain(team.Name);
    }

    private static string NewInviteCode() =>
        new(Enumerable.Range(0, TeamInviteCodes.Length)
            .Select(_ => TeamInviteCodes.Alphabet[Random.Shared.Next(TeamInviteCodes.Alphabet.Length)])
            .ToArray());
}
