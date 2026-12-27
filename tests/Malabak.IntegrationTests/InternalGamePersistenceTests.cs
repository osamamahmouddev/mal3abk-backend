using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class InternalGamePersistenceTests
{
    private static readonly DateTime _now = new(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
    private static MatchesDbContext Open() => new(new DbContextOptionsBuilder<MatchesDbContext>()
        .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
            n => n.MigrationsHistoryTable("__EFMigrationsHistory", MatchesDbContext.Schema)).Options, new FakeClock(_now));

    [Fact]
    public async Task Save_GameAndRsvp_RoundTripsWithTransactionalOutboxAsync()
    {
        var playerId = Guid.NewGuid();
        var game = InternalGame.Create(Guid.NewGuid(), playerId, "Integration training", "Cairo",
            _now.AddHours(3), _now.AddHours(2), 60, 5, _now).Value;
        game.Respond(playerId, MatchAttendanceStatus.Going, _now);
        game.SetSquads(
            new Dictionary<Guid, (InternalGameSide, int?)>
            {
                [playerId] = (InternalGameSide.A, 2)
            },
            new HashSet<Guid> { playerId },
            _now).IsSuccess.Should().BeTrue();
        await using (var db = Open())
        {
            await db.Database.MigrateAsync();
            db.InternalGames.Add(game);
            await db.SaveChangesAsync();
            (await db.OutboxMessages.AnyAsync(x => x.Content.Contains(game.Id.ToString()))).Should().BeTrue();
        }
        await using var read = Open();
        var saved = await read.InternalGames.Include(x => x.Participants).SingleAsync(x => x.Id == game.Id);
        saved.Title.Should().Be("Integration training");
        saved.Participants.Should().ContainSingle(p => p.PlayerId == playerId && p.Attendance == MatchAttendanceStatus.Going);
        saved.Participants.Single().PositionIndex.Should().Be(2);
        saved.StartsAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        saved.RowVersion.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Save_ConcurrentAttendanceUpdates_RejectsLoserAndRollsBackChildInsertAsync()
    {
        var game = InternalGame.Create(Guid.NewGuid(), Guid.NewGuid(), "Concurrency training", null,
            _now.AddHours(3), _now.AddHours(2), 60, 5, _now).Value;
        await using (var seed = Open())
        {
            await seed.Database.MigrateAsync();
            seed.InternalGames.Add(game);
            await seed.SaveChangesAsync();
        }
        await using var first = Open();
        await using var second = Open();
        var a = await first.InternalGames.Include(x => x.Participants).SingleAsync(x => x.Id == game.Id);
        var b = await second.InternalGames.Include(x => x.Participants).SingleAsync(x => x.Id == game.Id);
        a.Respond(Guid.NewGuid(), MatchAttendanceStatus.Going, _now);
        b.Respond(Guid.NewGuid(), MatchAttendanceStatus.Maybe, _now);
        await first.SaveChangesAsync();
        var conflictingSave = async () => await second.SaveChangesAsync();
        await conflictingSave.Should().ThrowAsync<DbUpdateConcurrencyException>();
        await using var verify = Open();
        var final = await verify.InternalGames.Include(x => x.Participants).SingleAsync(x => x.Id == game.Id);
        final.Participants.Should().ContainSingle(p => p.Attendance == MatchAttendanceStatus.Going);
    }
}
