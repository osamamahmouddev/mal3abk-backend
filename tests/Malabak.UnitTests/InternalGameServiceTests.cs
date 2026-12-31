using FluentAssertions;
using Malabak.Modules.Matches.Application.InternalGames;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Domain.Events;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class InternalGameServiceTests : IDisposable
{
    private readonly MatchesDbContext _db = new(new DbContextOptionsBuilder<MatchesDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Members _members = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc));
    private InternalGameService Service => new(_db, _members, _members, new Accounts(), _clock);
    public void Dispose() => _db.Dispose();
    private InternalGameInput Input => new("Training", null, _clock.UtcNow.AddHours(3), _clock.UtcNow.AddHours(2), 60, 5);
    private async Task<InternalGameDto> CreateAsync() => (await Service.CreateAsync(_members.Team, _members.Captain, Input, CancellationToken.None)).Value;

    [Fact]
    public async Task Lifecycle_FinalizeThenWithdrawAndReschedule_RequiresNewRsvpAsync()
    {
        while (_members.Active.Count < 12) _members.Active.Add(Guid.NewGuid());
        var game = await CreateAsync();
        foreach (var player in _members.Active)
        {
            var responded = await Service.RespondAsync(game.Id, player, new(game.Version, MatchAttendanceStatus.Going), CancellationToken.None);
            responded.IsSuccess.Should().BeTrue();
            game = responded.Value;
        }
        var assignments = game.Participants.Select((p, i) => new InternalGameAssignment(p.PlayerId,
            i switch { < 5 => InternalGameSide.A, < 10 => InternalGameSide.B, _ => InternalGameSide.Bench })).ToArray();
        game = (await Service.SetSquadsAsync(game.Id, _members.Captain, new(game.Version, assignments), CancellationToken.None)).Value;
        game = (await Service.FinalizeAsync(game.Id, _members.Captain, game.Version, CancellationToken.None)).Value;
        game.Status.Should().Be(InternalGameStatus.Finalized);

        var withdrawing = game.Participants.First(p => p.Side == InternalGameSide.A).PlayerId;
        game = (await Service.RespondAsync(game.Id, withdrawing, new(game.Version, MatchAttendanceStatus.NotGoing), CancellationToken.None)).Value;
        game.Status.Should().Be(InternalGameStatus.Open);
        game.CanFinalize.Should().BeFalse();
        game.Participants.Single(p => p.PlayerId == withdrawing).Side.Should().BeNull();

        var changed = new InternalGameUpdate(game.Version, game.Title, game.Location,
            game.StartsAtUtc.AddDays(1), game.ResponseDeadlineUtc.AddDays(1), game.DurationMinutes, game.PlayersPerSide);
        game = (await Service.UpdateAsync(game.Id, _members.Captain, changed, CancellationToken.None)).Value;
        game.Participants.Should().OnlyContain(p => p.Attendance == null && p.Side == null);
    }

    [Fact]
    public async Task Reminder_OnlyUnansweredActiveMembers_ReceiveGameDeepLinkDataAsync()
    {
        var game = await CreateAsync();
        await Service.RespondAsync(game.Id, _members.Member, new(game.Version, MatchAttendanceStatus.Maybe), CancellationToken.None);
        var publisher = new Notifications();
        var handler = new InternalGameNotificationHandler(_db, _members, publisher);
        var eventId = Guid.NewGuid();

        await handler.HandleAsync(new InternalGameChangedDomainEvent(eventId, _clock.UtcNow,
            game.Id, game.TeamId, game.Title, "reminder"));

        publisher.Items.Should().ContainSingle();
        var notification = publisher.Items.Single();
        notification.UserId.Should().Be(_members.Captain);
        notification.Type.Should().Be(NotificationTypes.InternalGameReminder);
        notification.Data["internalGameId"].Should().Be(game.Id.ToString("D"));
        notification.DedupeKey.Should().Be($"internal-game:{eventId}");
    }

    [Fact]
    public async Task CreatedGame_NotifiesEveryActiveTeamMemberAsync()
    {
        var game = await CreateAsync();
        var publisher = new Notifications();
        var handler = new InternalGameNotificationHandler(_db, _members, publisher);
        var eventId = Guid.NewGuid();

        await handler.HandleAsync(new InternalGameChangedDomainEvent(eventId, _clock.UtcNow,
            game.Id, game.TeamId, game.Title, "created"));

        publisher.Items.Select(x => x.UserId).Should().BeEquivalentTo(_members.Active);
        publisher.Items.Should().OnlyContain(x => x.Type == NotificationTypes.InternalGameChanged);
        publisher.Items.Should().OnlyContain(x => x.Data["internalGameId"] == game.Id.ToString("D"));
    }

    [Fact]
    public async Task Create_MemberWhoIsNotLeader_ForbiddenAsync()
    {
        var result = await Service.CreateAsync(_members.Team, _members.Member, Input, CancellationToken.None);
        result.Error.Should().Be(InternalGameErrors.Forbidden);
    }

    [Fact]
    public async Task ReadAndRespond_Outsider_ForbiddenAsync()
    {
        var game = await CreateAsync();
        var outsider = Guid.NewGuid();
        (await Service.GetAsync(game.Id, outsider, false, CancellationToken.None)).Error.Should().Be(InternalGameErrors.Forbidden);
        (await Service.RespondAsync(game.Id, outsider, new(game.Version, MatchAttendanceStatus.Going), CancellationToken.None))
            .Error.Should().Be(InternalGameErrors.Forbidden);
        (await Service.ListAsync(_members.Team, outsider, 1, 20, false, CancellationToken.None)).Error.Should().Be(InternalGameErrors.Forbidden);
    }

    [Fact]
    public async Task Respond_CanChangeOnlyOwnAttendance_AndShowsUnansweredMembersAsync()
    {
        var game = await CreateAsync();
        game.Participants.Should().HaveCount(2).And.OnlyContain(p => p.Attendance == null);
        var result = await Service.RespondAsync(game.Id, _members.Member, new(game.Version, MatchAttendanceStatus.Going), CancellationToken.None);
        result.IsSuccess.Should().BeTrue(result.Error.ToString());
        result.Value.Participants.Single(p => p.PlayerId == _members.Member).Attendance.Should().Be(MatchAttendanceStatus.Going);
        result.Value.Participants.Single(p => p.PlayerId == _members.Captain).Attendance.Should().BeNull();
    }

    [Fact]
    public async Task Update_StaleVersion_ConflictWithoutOverwritingAsync()
    {
        var game = await CreateAsync();
        await Service.RespondAsync(game.Id, _members.Member, new(game.Version, MatchAttendanceStatus.Going), CancellationToken.None);
        var input = Input;
        var result = await Service.UpdateAsync(game.Id, _members.Captain,
            new(game.Version, "Changed", null, input.StartsAtUtc, input.ResponseDeadlineUtc, 60, 5), CancellationToken.None);
        result.Error.Should().Be(InternalGameErrors.Stale);
        (await Service.GetAsync(game.Id, _members.Captain, false, CancellationToken.None)).Value.Title.Should().Be("Training");
    }

    [Fact]
    public async Task SetSquads_DuplicatePlayer_ReturnsValidationAsync()
    {
        var game = await CreateAsync();
        var duplicate = new InternalGameAssignment(_members.Member, InternalGameSide.A);
        var result = await Service.SetSquadsAsync(game.Id, _members.Captain, new(game.Version, [duplicate, duplicate]), CancellationToken.None);
        result.Error.Should().Be(InternalGameErrors.InvalidSquads);
    }

    [Fact]
    public async Task SetSquads_PositionIndexIsReturnedForInteractiveLineupAsync()
    {
        var game = await CreateAsync();
        var response = await Service.RespondAsync(
            game.Id,
            _members.Member,
            new(game.Version, MatchAttendanceStatus.Going),
            CancellationToken.None);
        game = response.Value;
        var assigned = await Service.SetSquadsAsync(
            game.Id,
            _members.Captain,
            new(game.Version,
            [new InternalGameAssignment(_members.Member, InternalGameSide.A, 2)]),
            CancellationToken.None);

        assigned.IsSuccess.Should().BeTrue();
        assigned.Value.Participants.Single(x => x.PlayerId == _members.Member)
            .Should().Match<InternalGameParticipantDto>(x =>
                x.Side == InternalGameSide.A && x.PositionIndex == 2);
    }

    [Fact]
    public async Task Get_DepartedMember_CannotReadAsync()
    {
        var game = await CreateAsync();
        _members.Active.Remove(_members.Member);
        (await Service.GetAsync(game.Id, _members.Member, false, CancellationToken.None)).Error.Should().Be(InternalGameErrors.Forbidden);
        (await Service.GetAsync(game.Id, _members.Captain, false, CancellationToken.None)).Value.Participants.Should().ContainSingle();
    }

    private sealed class Notifications : INotificationPublisher
    {
        public List<NotificationRequest> Items { get; } = [];
        public Task PublishAsync(NotificationRequest request, CancellationToken cancellationToken = default)
        {
            Items.Add(request);
            return Task.CompletedTask;
        }
    }

    private sealed class Members : ITeamMembershipChecker, ITeamCaptaincyChecker
    {
        public Guid Team { get; } = Guid.NewGuid();
        public Guid Captain { get; } = Guid.NewGuid();
        public Guid Member { get; } = Guid.NewGuid();
        public HashSet<Guid> Active { get; }
        public Members() => Active = [Captain, Member];
        public Task<bool> IsActiveMemberAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default) => Task.FromResult(teamId == Team && Active.Contains(playerId));
        public Task<IReadOnlySet<Guid>> GetActiveTeamIdsAsync(Guid playerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlySet<Guid>>(Active.Contains(playerId) ? new HashSet<Guid> { Team } : new HashSet<Guid>());
        public Task<IReadOnlyList<Guid>> GetActiveMemberPlayerIdsAsync(Guid teamId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>(teamId == Team ? Active.ToArray() : []);
        public Task<bool> IsCaptainOrViceCaptainAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default) => Task.FromResult(teamId == Team && playerId == Captain);
        public Task<Guid?> GetCaptainPlayerIdAsync(Guid teamId, CancellationToken cancellationToken = default) => Task.FromResult<Guid?>(Captain);
        public Task<string?> GetTeamNameAsync(Guid teamId, CancellationToken cancellationToken = default) => Task.FromResult<string?>("Team");
        public Task<bool> CanBeChallengedAsync(Guid teamId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class Accounts : IUserAccountsContract
    {
        public string? NormalizePhone(string phoneNumber) => phoneNumber;
        public Task<bool> MatchesContactAsync(Guid userId, string? email, string? normalizedPhone, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyDictionary<Guid, string>> GetFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task GrantRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendStaffInvitationAsync(string? email, string? normalizedPhone, string venueName, string role, string rawToken, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
