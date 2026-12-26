using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class TeamRecentFormProviderIntegrationTests
{
    [Fact]
    public async Task GetLastFiveResults_NoCompletedMatches_ReturnsEmptyOnPostgresAsync()
    {
        var options = new DbContextOptionsBuilder<MatchesDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MatchesDbContext.Schema))
            .Options;
        await using var db = new MatchesDbContext(options);
        await db.Database.MigrateAsync();

        var provider = new TeamRecentFormProvider(db);
        var result = await provider.GetLastFiveResultsAsync([Guid.NewGuid()]);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetLastFiveResults_ReturnsNewestConfirmedOutcomesForBothTeamsAsync()
    {
        var options = new DbContextOptionsBuilder<MatchesDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MatchesDbContext.Schema))
            .Options;
        await using var db = new MatchesDbContext(options);
        await db.Database.MigrateAsync();

        var home = Guid.NewGuid();
        var away = Guid.NewGuid();
        var now = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
        for (var day = 1; day <= 7; day++)
        {
            var match = Match.Schedule(null, home, away, now.AddDays(-day).AddHours(-2),
                60, null, null, null, null, null, now.AddDays(-day).AddHours(-3)).Value;
            var homeGoals = day % 3 == 0 ? 1 : 2;
            var awayGoals = day % 3 == 0 ? 1 : 0;
            match.SubmitResult(homeGoals, awayGoals, home, Guid.NewGuid(), now.AddDays(-day));
            match.VerifyResult(MatchVerificationAction.Confirm, away, Guid.NewGuid(), null, now.AddDays(-day));
            db.Matches.Add(match);
        }
        await db.SaveChangesAsync();

        var result = await new TeamRecentFormProvider(db).GetLastFiveResultsAsync([home, away]);

        result[home].Should().Equal("win", "win", "draw", "win", "win");
        result[away].Should().Equal("loss", "loss", "draw", "loss", "loss");
    }
}
