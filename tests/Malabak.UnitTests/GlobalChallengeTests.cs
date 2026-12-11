using FluentAssertions;
using Malabak.Modules.Matches.Application.Challenges.GetAllChallenges;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class GlobalChallengeTests
{
    private static MatchesDbContext CreateDb() => new(
        new DbContextOptionsBuilder<MatchesDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task GetAllChallenges_ReturnsTeamPairAndScheduleWithoutPrivateFieldsAsync()
    {
        await using var db = CreateDb();
        var challengerTeamId = Guid.NewGuid();
        var challengedTeamId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var challenge = TeamChallenge.Create(
            Guid.NewGuid(),
            challengerTeamId,
            challengedTeamId,
            Guid.NewGuid(),
            createdAt.AddDays(2),
            createdAt,
            proposedVenueName: "Nile Arena",
            notes: "Private captain note").Value;
        db.TeamChallenges.Add(challenge);
        await db.SaveChangesAsync();

        var checker = new FakeCaptaincyChecker();
        checker.Names[challengerTeamId] = "Falcons";
        checker.Names[challengedTeamId] = "Lions";

        var result = await new GetAllChallengesHandler(db, checker).HandleAsync(
            new GetAllChallengesQuery(PageSize: 20));

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Should().ContainSingle(item =>
            item.ChallengerTeamName == "Falcons"
            && item.ChallengedTeamName == "Lions"
            && item.ProposedVenueName == "Nile Arena"
            && item.ProposedDateUtc == createdAt.AddDays(2));
    }

    [Fact]
    public async Task GetAllChallenges_ClampsInvalidPaginationAndFiltersByStatusAsync()
    {
        await using var db = CreateDb();
        var challengedTeamId = Guid.NewGuid();
        var challengedCaptainId = Guid.NewGuid();
        var first = TeamChallenge.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateTime.UtcNow.AddDays(1), DateTime.UtcNow).Value;
        var second = TeamChallenge.Create(
            Guid.NewGuid(), Guid.NewGuid(), challengedTeamId, Guid.NewGuid(),
            DateTime.UtcNow.AddDays(2), DateTime.UtcNow).Value;
        second.Accept(challengedTeamId, challengedCaptainId, DateTime.UtcNow);
        db.TeamChallenges.AddRange(first, second);
        await db.SaveChangesAsync();

        var result = await new GetAllChallengesHandler(db, new FakeCaptaincyChecker()).HandleAsync(
            new GetAllChallengesQuery(ChallengeStatus.Accepted, Page: 0, PageSize: 99));

        result.IsSuccess.Should().BeTrue();
        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Should().ContainSingle(item => item.Status == ChallengeStatus.Accepted);
    }

    private sealed class FakeCaptaincyChecker : ITeamCaptaincyChecker
    {
        public Dictionary<Guid, string> Names { get; } = [];

        public Task<bool> IsCaptainOrViceCaptainAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<Guid?> GetCaptainPlayerIdAsync(Guid teamId, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);

        public Task<bool> CanBeChallengedAsync(Guid teamId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<string?> GetTeamNameAsync(Guid teamId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(Names.GetValueOrDefault(teamId));
    }
}
