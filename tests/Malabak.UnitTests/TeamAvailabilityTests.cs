using FluentAssertions;
using Malabak.Modules.Matches.Application.Challenges.GetTeamAvailability;
using Malabak.Modules.Matches.Application.Challenges.SendChallenge;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class TeamAvailabilityTests
{
    private static readonly DateTime _now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Availability_returns_busy_intervals_and_free_start_timesAsync()
    {
        await using var db = CreateDb();
        var teamId = Guid.NewGuid();
        var opponentId = Guid.NewGuid();
        var busy = Match.Schedule(
            null,
            teamId,
            opponentId,
            _now.AddHours(2),
            60,
            null,
            null,
            null,
            null,
            null,
            _now).Value;
        db.Matches.Add(busy);
        await db.SaveChangesAsync();

        var result = await new GetTeamAvailabilityHandler(
            db,
            new FakeCaptaincyChecker()
        ).HandleAsync(new GetTeamAvailabilityQuery(
            teamId,
            opponentId,
            Guid.NewGuid(),
            _now.AddHours(1),
            _now.AddHours(5),
            60));

        result.IsSuccess.Should().BeTrue();
        result.Value.BusyIntervals.Should().ContainSingle(interval =>
            interval.StartUtc == _now.AddHours(2) && interval.EndUtc == _now.AddHours(3));
        result.Value.AvailableStartsUtc.Should().Contain(_now.AddHours(1));
        result.Value.AvailableStartsUtc.Should().Contain(_now.AddHours(3));
        result.Value.AvailableStartsUtc.Should().NotContain(_now.AddHours(2));
    }

    [Fact]
    public async Task Sending_a_challenge_rejects_a_conflicting_team_scheduleAsync()
    {
        await using var db = CreateDb();
        var teamId = Guid.NewGuid();
        var opponentId = Guid.NewGuid();
        var scheduled = Match.Schedule(
            null,
            teamId,
            Guid.NewGuid(),
            _now.AddDays(1),
            90,
            null,
            null,
            null,
            null,
            null,
            _now).Value;
        db.Matches.Add(scheduled);
        await db.SaveChangesAsync();

        var result = await new SendChallengeHandler(
            db,
            new FakeCaptaincyChecker(),
            new FakeNotifications(),
            new FakeClock(_now)).HandleAsync(new SendChallengeCommand(
                teamId,
                opponentId,
                Guid.NewGuid(),
                _now.AddDays(1).AddMinutes(30),
                60,
                null,
                null,
                null,
                null));

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(MatchErrors.ScheduleConflict);
    }

    [Fact]
    public async Task Availability_rejects_a_non_captain_caller_Async()
    {
        await using var db = CreateDb();
        var checker = new FakeCaptaincyChecker { IsCaptain = false };

        var result = await new GetTeamAvailabilityHandler(db, checker).HandleAsync(
            new GetTeamAvailabilityQuery(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                _now,
                _now.AddHours(2),
                60));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    private static MatchesDbContext CreateDb() => new(
        new DbContextOptionsBuilder<MatchesDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private sealed class FakeCaptaincyChecker : ITeamCaptaincyChecker
    {
        public bool IsCaptain { get; init; } = true;

        public Task<bool> IsCaptainOrViceCaptainAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default)
            => Task.FromResult(IsCaptain);

        public Task<Guid?> GetCaptainPlayerIdAsync(Guid teamId, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);

        public Task<string?> GetTeamNameAsync(Guid teamId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>("فريق تجريبي");

        public Task<bool> CanBeChallengedAsync(Guid teamId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
    }

    private sealed class FakeNotifications : INotificationPublisher
    {
        public Task PublishAsync(NotificationRequest request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
