using FluentAssertions;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Application.Matches.BookingWatch;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>An agreed match must get its pitch booked: reminded, told when the hour is taken, called off at the deadline.</summary>
public sealed class MatchBookingWatchTests
{
    private static readonly DateTime _now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private readonly FakeClock _clock = new(_now);
    private readonly Guid _home = Guid.NewGuid();
    private readonly Guid _away = Guid.NewGuid();
    private readonly Guid _homeCaptain = Guid.NewGuid();
    private readonly Guid _awayCaptain = Guid.NewGuid();
    private readonly Guid _venue = Guid.NewGuid();
    private readonly Guid _pitch = Guid.NewGuid();
    private readonly Bookings _bookings = new();
    private readonly Notifications _sent = new();

    [Fact]
    public async Task An_unbooked_match_is_reminded_once_three_hours_before_kick_offAsync()
    {
        await using var db = NewDb();
        var match = Add(db, _now.AddHours(2.5));
        var later = Add(db, _now.AddHours(5));
        await db.SaveChangesAsync();

        var first = await Watch(db).RunAsync();
        var again = await Watch(db).RunAsync();

        first.Reminded.Should().Be(1);
        again.Reminded.Should().Be(0);
        _sent.Published.Should().HaveCount(2).And.OnlyContain(n => n.Type == NotificationTypes.MatchBookingReminder);
        _sent.Published.Select(n => n.UserId).Should().BeEquivalentTo([_homeCaptain, _awayCaptain]);
        match.BookingReminderSentAtUtc.Should().Be(_now);
        later.BookingReminderSentAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task An_unbooked_match_is_called_off_an_hour_before_kick_off_for_both_teamsAsync()
    {
        await using var db = NewDb();
        var match = Add(db, _now.AddMinutes(50));
        await db.SaveChangesAsync();

        var result = await Watch(db).RunAsync();

        result.CancelledUnbooked.Should().Be(1);
        match.Status.Should().Be(MatchStatus.Cancelled);
        match.CancellationKind.Should().Be(MatchCancellationKind.NotBooked);
        match.CancelledByTeamId.Should().BeNull();
        _sent.Published.Should().HaveCount(2).And.OnlyContain(n => n.Type == NotificationTypes.MatchCancelledNotBooked);
    }

    [Fact]
    public async Task An_overdue_unbooked_match_is_called_off_even_if_the_deadline_was_missedAsync()
    {
        await using var db = NewDb();
        var match = Add(db, _now.AddMinutes(-10));
        await db.SaveChangesAsync();

        var result = await Watch(db).RunAsync();

        result.CancelledUnbooked.Should().Be(1);
        match.Status.Should().Be(MatchStatus.Cancelled);
        match.CancellationKind.Should().Be(MatchCancellationKind.NotBooked);
        _sent.Published.Should().HaveCount(2).And.OnlyContain(n => n.Type == NotificationTypes.MatchCancelledNotBooked);
    }

    [Fact]
    public async Task A_booked_match_is_left_alone_whether_booked_on_Malabak_or_outsideAsync()
    {
        await using var db = NewDb();
        var booking = Guid.NewGuid();
        _bookings.Holding.Add(booking);
        var onMalabak = Add(db, _now.AddMinutes(50), bookingId: booking);
        var outside = Match.Schedule(null, _home, _away, _now.AddMinutes(50), 60, null, null, null, null, null, _now.AddDays(-1),
            ExternalVenue.Create("ملعب حلوان", 29.84, 31.3, "01001234567").Value).Value;
        outside.ConfirmVenueBooking(_home, _homeCaptain, _now.AddDays(-1));
        db.Matches.Add(outside);
        await db.SaveChangesAsync();

        var result = await Watch(db).RunAsync();

        result.Should().Be(new MatchBookingWatchResult(0, 0, 0));
        onMalabak.Status.Should().Be(MatchStatus.Scheduled);
        outside.Status.Should().Be(MatchStatus.Scheduled);
    }

    [Fact]
    public async Task When_the_hour_is_booked_by_someone_else_the_teams_move_to_another_without_blameAsync()
    {
        await using var db = NewDb();
        var match = Add(db, _now.AddHours(6), venueId: _venue, pitchId: _pitch);
        await db.SaveChangesAsync();
        _bookings.Busy.Add(new UpcomingBookingRef(Guid.NewGuid(), "MB-1", _pitch, _now.AddHours(6), _now.AddHours(7), "Confirmed"));

        var result = await Watch(db).RunAsync();

        result.SlotsTaken.Should().Be(1);
        match.SlotTakenAtUtc.Should().Be(_now);
        _sent.Published.Should().HaveCount(2).And.OnlyContain(n => n.Type == NotificationTypes.MatchSlotTaken);

        var commitments = new MatchCommitments(db, Teams(), _sent, _clock);
        var moved = await commitments.ProposeNewTimeAsync(match.Id, _away, _awayCaptain, new ProposeNewMatchTimeRequest(_now.AddHours(8)));

        moved.IsSuccess.Should().BeTrue();
        moved.Value.ChallengerTeamId.Should().Be(_away);
        moved.Value.ProposedVenueId.Should().Be(_venue);
        match.CancellationKind.Should().Be(MatchCancellationKind.SlotTaken);
        (await db.TeamChallenges.CountAsync()).Should().Be(1);
        _sent.Published.Should().Contain(n => n.Type == NotificationTypes.TeamChallengeReceived && n.UserId == _homeCaptain);
    }

    [Fact]
    public async Task Only_a_match_whose_hour_was_taken_can_move_and_only_by_its_captainsAsync()
    {
        await using var db = NewDb();
        var match = Add(db, _now.AddHours(6), venueId: _venue, pitchId: _pitch);
        await db.SaveChangesAsync();
        var commitments = new MatchCommitments(db, Teams(), _sent, _clock);

        (await commitments.ProposeNewTimeAsync(match.Id, _home, _homeCaptain, new(_now.AddHours(8)))).Error.Should().Be(MatchErrors.InvalidStatus);
        (await commitments.ProposeNewTimeAsync(match.Id, _home, Guid.NewGuid(), new(_now.AddHours(8)))).Error.Should().Be(MatchErrors.NotAuthorizedCaptain);
        match.Status.Should().Be(MatchStatus.Scheduled);
    }

    [Fact]
    public void A_team_may_withdraw_even_after_agreeing_but_late_withdrawals_count_against_it()
    {
        var early = Match.Schedule(null, _home, _away, _now.AddHours(5), 60, null, null, null, null, null, _now.AddDays(-1)).Value;
        var late = Match.Schedule(null, _home, _away, _now.AddHours(2), 60, null, null, null, null, null, _now.AddDays(-1)).Value;
        var started = Match.Schedule(null, _home, _away, _now.AddMinutes(-10), 60, null, null, null, null, null, _now.AddDays(-1)).Value;

        early.Cancel(_away, "ناقصنا لعيبة", _now).IsSuccess.Should().BeTrue();
        late.Cancel(_away, "ظرف طارئ", _now).IsSuccess.Should().BeTrue();

        early.CancellationKind.Should().Be(MatchCancellationKind.TeamWithdrew);
        late.CancellationKind.Should().Be(MatchCancellationKind.LateWithdrawal);
        late.CancelledByTeamId.Should().Be(_away);
        started.Cancel(_away, "x", _now).Error.Should().Be(MatchErrors.InvalidStatus);
    }

    [Fact]
    public async Task A_teams_record_counts_its_own_withdrawals_and_every_unbooked_matchAsync()
    {
        await using var db = NewDb();
        var withdrew = Add(db, _now.AddHours(2));
        withdrew.Cancel(_away, "ظرف", _now);
        var unbooked = Add(db, _now.AddMinutes(30));
        unbooked.CancelUnbooked(_now);
        var homeWithdrew = Add(db, _now.AddHours(10));
        homeWithdrew.Cancel(_home, "ظرف", _now);
        await db.SaveChangesAsync();

        var away = await new MatchCommitments(db, Teams(), _sent, _clock).GetReliabilityAsync(_away);

        away.Should().Be(new TeamReliabilityDto(_away, 90, 0, 0, 1, 1));
    }

    private Match Add(MatchesDbContext db, DateTime startUtc, Guid? bookingId = null, Guid? venueId = null, Guid? pitchId = null)
    {
        var match = Match.Schedule(null, _home, _away, startUtc, 60, pitchId, venueId, venueId is null ? null : "ملعب النصر", bookingId, null,
            _now.AddDays(-1)).Value;
        db.Matches.Add(match);
        return match;
    }

    private MatchBookingWatch Watch(MatchesDbContext db) => new(db, _bookings, _bookings, _bookings, Teams(), _sent, _clock);

    private Captains Teams() => new([(_home, "الصقور", _homeCaptain), (_away, "النسور", _awayCaptain)]);

    private static MatchesDbContext NewDb() =>
        new(new DbContextOptionsBuilder<MatchesDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class Bookings : IBookingActivityReader, IUpcomingBookingsReader, IVenueCapacityReader
    {
        public HashSet<Guid> Holding { get; } = [];
        public List<UpcomingBookingRef> Busy { get; } = [];

        public Task<IReadOnlySet<Guid>> GetHoldingAsync(IReadOnlyCollection<Guid> bookingIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(bookingIds.Where(Holding.Contains).ToHashSet());

        public Task<IReadOnlyList<UpcomingBookingRef>> GetActiveAsync(
            IReadOnlyCollection<Guid> pitchIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UpcomingBookingRef>>(
                Busy.Where(b => pitchIds.Contains(b.PitchId) && b.StartUtc < toUtc && fromUtc < b.EndUtc).ToList());

        public Task<IReadOnlyDictionary<DateOnly, int>> GetOpenMinutesAsync(
            Guid venueId, DateOnly from, DateOnly to, Guid? pitchId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<DateOnly, int>>(new Dictionary<DateOnly, int>());

        public Task<IReadOnlyList<PitchOpenMinutes>> GetOpenMinutesByPitchAsync(
            Guid venueId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PitchOpenMinutes>>([]);
    }

    private sealed class Captains((Guid Id, string Name, Guid Captain)[] teams) : ITeamCaptaincyChecker
    {
        public Task<bool> IsCaptainOrViceCaptainAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Any(t => t.Id == teamId && t.Captain == playerId));

        public Task<Guid?> GetCaptainPlayerIdAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Where(t => t.Id == teamId).Select(t => (Guid?)t.Captain).FirstOrDefault());

        public Task<string?> GetTeamNameAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Where(t => t.Id == teamId).Select(t => t.Name).FirstOrDefault());

        public Task<bool> CanBeChallengedAsync(Guid teamId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class Notifications : INotificationPublisher
    {
        public List<NotificationRequest> Published { get; } = [];

        public Task PublishAsync(NotificationRequest request, CancellationToken cancellationToken = default)
        {
            Published.Add(request);
            return Task.CompletedTask;
        }
    }
}
