using FluentAssertions;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Domain.Events;
using Xunit;

namespace Malabak.UnitTests;

public sealed class InternalGameTests
{
    private static readonly DateTime _now = new(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
    private static Guid Player(int n) => new(n, 0, 0, new byte[8]);
    private static InternalGame Create() => InternalGame.Create(Player(100), Player(1), "Training", null,
        _now.AddHours(3), _now.AddHours(2), 60, 5, _now).Value;

    private static (InternalGame Game, HashSet<Guid> Members) FullSquads()
    {
        var game = Create();
        var members = Enumerable.Range(1, 12).Select(Player).ToHashSet();
        foreach (var member in members) game.Respond(member, MatchAttendanceStatus.Going, _now);
        var squads = members.Take(10).Select((id, i) => new { id, side = i < 5 ? InternalGameSide.A : InternalGameSide.B })
            .ToDictionary(x => x.id, x => x.side);
        game.SetSquads(squads, members, _now).IsSuccess.Should().BeTrue();
        return (game, members);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(12)]
    public void Create_UnsupportedSize_Fails(int size)
    {
        var result = InternalGame.Create(Player(100), Player(1), "Training", null,
            _now.AddHours(3), _now.AddHours(2), 60, size, _now);
        result.Error.Should().Be(InternalGameErrors.InvalidInput);
    }

    [Fact]
    public void Create_InvalidDeadlineOrNonUtc_Fails()
    {
        InternalGame.Create(Player(100), Player(1), "Training", null, _now.AddHours(3), _now.AddHours(4), 60, 5, _now)
            .IsFailure.Should().BeTrue();
        InternalGame.Create(Player(100), Player(1), "Training", null,
            DateTime.SpecifyKind(_now.AddHours(3), DateTimeKind.Unspecified), _now.AddHours(2), 60, 5, _now)
            .IsFailure.Should().BeTrue();
    }

    [Fact]
    public void SetSquads_UnconfirmedOrInactiveOrOversized_Fails()
    {
        var game = Create();
        var members = Enumerable.Range(1, 12).Select(Player).ToHashSet();
        game.SetSquads(new Dictionary<Guid, InternalGameSide> { [Player(1)] = InternalGameSide.A }, members, _now)
            .IsFailure.Should().BeTrue();
        foreach (var id in members) game.Respond(id, MatchAttendanceStatus.Going, _now);
        game.SetSquads(members.Take(6).ToDictionary(id => id, _ => InternalGameSide.A), members, _now)
            .IsFailure.Should().BeTrue();
        members.Remove(Player(1));
        game.SetSquads(new Dictionary<Guid, InternalGameSide> { [Player(1)] = InternalGameSide.A }, members, _now)
            .IsFailure.Should().BeTrue();
    }

    [Fact]
    public void SetSquads_PositionsArePersistedAndMustBeUniqueWithinEachSide()
    {
        var game = Create();
        var members = Enumerable.Range(1, 10).Select(Player).ToHashSet();
        foreach (var member in members) game.Respond(member, MatchAttendanceStatus.Going, _now);
        var assignments = members.Select((id, index) => new
        {
            id,
            side = index < 5 ? InternalGameSide.A : InternalGameSide.B,
            position = index % 5
        })
            .ToDictionary(x => x.id, x => (x.side, (int?)x.position));

        game.SetSquads(assignments, members, _now).IsSuccess.Should().BeTrue();
        game.Participants.Should().ContainSingle(x =>
            x.Side == InternalGameSide.A && x.PositionIndex == 2);

        assignments[Player(1)] = (InternalGameSide.A, 1);
        assignments[Player(2)] = (InternalGameSide.A, 1);
        game.SetSquads(assignments, members, _now).Error.Should().Be(InternalGameErrors.InvalidSquads);
    }

    [Fact]
    public void Finalize_CompleteSquads_SucceedsWithoutCompetitiveResultEvent()
    {
        var (game, members) = FullSquads();
        game.FinalizeSquads(members, _now).IsSuccess.Should().BeTrue();
        game.Status.Should().Be(InternalGameStatus.Finalized);
        game.DomainEvents.Should().OnlyContain(e => e is InternalGameChangedDomainEvent);
        game.Participants.Count(p => p.Side is null).Should().Be(2);
    }

    [Fact]
    public void Finalize_IncompleteSquads_Fails()
    {
        Create().FinalizeSquads(new HashSet<Guid>(), _now).Error.Should().Be(InternalGameErrors.IncompleteSquads);
    }

    [Fact]
    public void Respond_AssignedPlayerWithdraws_ReopensAndClearsAssignment()
    {
        var (game, members) = FullSquads();
        game.FinalizeSquads(members, _now);
        var assigned = game.Participants.First(p => p.Side == InternalGameSide.A);
        var version = game.Version;
        game.Respond(assigned.PlayerId, MatchAttendanceStatus.NotGoing, _now).IsSuccess.Should().BeTrue();
        game.Status.Should().Be(InternalGameStatus.Open);
        assigned.Side.Should().BeNull();
        game.Version.Should().BeGreaterThan(version);
    }

    [Fact]
    public void Respond_BenchPlayerWithdraws_KeepsCompleteSquadsFinalized()
    {
        var (game, members) = FullSquads();
        var squads = game.Participants.Where(p => p.Side.HasValue).ToDictionary(p => p.PlayerId, p => p.Side!.Value);
        var reserve = game.Participants.First(p => p.Side is null).PlayerId;
        squads.Add(reserve, InternalGameSide.Bench);
        game.SetSquads(squads, members, _now);
        game.FinalizeSquads(members, _now);
        game.ClearDomainEvents();

        game.Respond(reserve, MatchAttendanceStatus.NotGoing, _now).IsSuccess.Should().BeTrue();

        game.Status.Should().Be(InternalGameStatus.Finalized);
        game.HasCompleteSquads(members).Should().BeTrue();
        game.Participants.Single(p => p.PlayerId == reserve).Side.Should().BeNull();
        game.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Reconcile_UnassignedMemberLeaves_KeepsCompleteSquadsFinalized()
    {
        var (game, members) = FullSquads();
        game.FinalizeSquads(members, _now);
        var departed = game.Participants.First(p => p.Side is null).PlayerId;
        members.Remove(departed);

        game.ReconcileMembers(members, _now);

        game.Status.Should().Be(InternalGameStatus.Finalized);
        game.HasCompleteSquads(members).Should().BeTrue();
        game.Participants.Single(p => p.PlayerId == departed).Attendance.Should().BeNull();
    }

    [Fact]
    public void Respond_DeadlineReached_Fails()
    {
        var game = Create();
        game.Respond(Player(1), MatchAttendanceStatus.Going, game.ResponseDeadlineUtc).Error.Should().Be(InternalGameErrors.Closed);
    }

    [Fact]
    public void Update_Rescheduled_ResetsRsvpAndAllocation()
    {
        var (game, members) = FullSquads();
        game.FinalizeSquads(members, _now);
        game.Update(game.Title, game.Location, _now.AddHours(4), _now.AddHours(3), 60, 5, _now).IsSuccess.Should().BeTrue();
        game.Status.Should().Be(InternalGameStatus.Open);
        game.Participants.Should().OnlyContain(x => x.Attendance == null && x.Side == null);
    }

    [Fact]
    public void Reconcile_DepartedMember_ReopensAndExcludesThemFromValidSquads()
    {
        var (game, members) = FullSquads();
        game.FinalizeSquads(members, _now);
        var departed = game.Participants.First(p => p.Side == InternalGameSide.A).PlayerId;
        members.Remove(departed);
        game.ReconcileMembers(members, _now);
        game.Status.Should().Be(InternalGameStatus.Open);
        game.HasCompleteSquads(members).Should().BeFalse();
        game.Participants.Single(p => p.PlayerId == departed).Side.Should().BeNull();
    }

    [Fact]
    public void Cancel_ReasonRequired_ThenPreventsWrites()
    {
        var game = Create();
        game.Cancel(" ", _now).Error.Should().Be(InternalGameErrors.ReasonRequired);
        game.Cancel("Rain", _now).IsSuccess.Should().BeTrue();
        game.Respond(Player(1), MatchAttendanceStatus.Going, _now).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void SendReminder_Retried_EnqueuesExactlyOnce()
    {
        var game = Create();
        game.ClearDomainEvents();
        game.SendReminder(_now); game.SendReminder(_now.AddMinutes(1));
        game.DomainEvents.Should().ContainSingle();
    }
}
