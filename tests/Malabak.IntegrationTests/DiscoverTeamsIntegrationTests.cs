using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.Teams.Queries.DiscoverTeams;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class DiscoverTeamsIntegrationTests
{
    private static readonly DateTime _nowUtc = new(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);

    private static DbContextOptions<TeamsDbContext> Options() =>
        new DbContextOptionsBuilder<TeamsDbContext>()
            .UseNpgsql(
                IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TeamsDbContext.Schema))
            .Options;

    private static DbContextOptions<MatchesDbContext> MatchesOptions() =>
        new DbContextOptionsBuilder<MatchesDbContext>()
            .UseNpgsql(
                IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MatchesDbContext.Schema))
            .Options;

    [Fact]
    public async Task DiscoverTeams_DefaultAndFilteredQueries_ExecuteOnPostgresAsync()
    {
        await using (var migrationDb = new TeamsDbContext(Options()))
        {
            await migrationDb.Database.MigrateAsync();
        }

        await using (var migrationDb = new MatchesDbContext(MatchesOptions()))
        {
            await migrationDb.Database.MigrateAsync();
        }

        var publicTeam = Team.Create(
            Guid.NewGuid(),
            "Discovery PostgreSQL FC",
            $"discovery-postgres-{Guid.NewGuid():N}",
            "Cairo",
            "Cairo",
            Guid.NewGuid(),
            NewInviteCode(),
            _nowUtc).Value;
        var privateTeam = Team.Create(
            Guid.NewGuid(),
            "Private Discovery PostgreSQL FC",
            $"private-discovery-postgres-{Guid.NewGuid():N}",
            "Cairo",
            "Cairo",
            Guid.NewGuid(),
            NewInviteCode(),
            _nowUtc,
            isPublic: false).Value;

        await using (var seedDb = new TeamsDbContext(Options()))
        {
            seedDb.Teams.AddRange(publicTeam, privateTeam);
            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = new TeamsDbContext(Options());
        await using var matchesDb = new MatchesDbContext(MatchesOptions());
        var handler = new DiscoverTeamsHandler(queryDb, new TeamRecentFormProvider(matchesDb));

        var defaultPage = await handler.HandleAsync(new DiscoverTeamsQuery(Page: 1, PageSize: 50));
        defaultPage.IsSuccess.Should().BeTrue();
        defaultPage.Value.Items.Should().ContainSingle(team => team.Id == publicTeam.Id);
        defaultPage.Value.Items.Should().NotContain(team => team.Id == privateTeam.Id);

        var filteredPage = await handler.HandleAsync(new DiscoverTeamsQuery(
            Search: "Discovery PostgreSQL",
            City: "Cairo",
            Page: 1,
            PageSize: 50));
        filteredPage.IsSuccess.Should().BeTrue();
        filteredPage.Value.Items.Should().ContainSingle(team => team.Id == publicTeam.Id);
    }

    private static string NewInviteCode() =>
        new(Enumerable.Range(0, TeamInviteCodes.Length)
            .Select(_ => TeamInviteCodes.Alphabet[Random.Shared.Next(TeamInviteCodes.Alphabet.Length)])
            .ToArray());
}
