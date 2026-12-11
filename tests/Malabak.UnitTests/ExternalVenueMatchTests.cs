using FluentAssertions;
using Malabak.Modules.Matches.Application.Challenges.RespondToChallenge;
using Malabak.Modules.Matches.Application.Challenges.SendChallenge;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Application.Matches.GetMatchById;
using Malabak.Modules.Matches.Application.Matches.GetUpcomingMatches;
using Malabak.Modules.Matches.Application.Matches.VenueBooking;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.Modules.Notifications.Domain;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>Teams can play at a pitch that is not on Malabak: name, location and number, booked by phone.</summary>
public sealed class ExternalVenueMatchTests
{
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc));
    private readonly Guid _teamA = Guid.NewGuid();
    private readonly Guid _teamB = Guid.NewGuid();
    private readonly Guid _captainA = Guid.NewGuid();
    private readonly Guid _captainB = Guid.NewGuid();
    private readonly Guid _memberB = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();

    private static readonly ExternalVenueRequest _helwanPitch = new("ملعب النادي الأهلي - حلوان", 29.8414, 31.3008, "02 2555 1234");

    [Theory]
    [InlineData("0100 123 4567", "01001234567")]
    [InlineData("+20 100-123-4567", "01001234567")]
    [InlineData("00201201234567", "01201234567")]
    [InlineData("٠١٥٥٥٥١٢٣٤٥", "01555512345")]
    [InlineData("(02) 2555.1234", "0225551234")]
    [InlineData("03 4567890", "034567890")]
    [InlineData("040 1234567", "0401234567")]
    public void Create_normalises_the_phone_number(string raw, string expected)
    {
        var venue = ExternalVenue.Create("  ملعب الشباب  ", 30.05, 31.23, raw);

        venue.IsSuccess.Should().BeTrue();
        venue.Value.PhoneNumber.Should().Be(expected);
        venue.Value.Name.Should().Be("ملعب الشباب");
    }

    [Theory]
    [InlineData("x", 30.0, 31.0, "01001234567", "ExternalVenue.InvalidName")]
    [InlineData("ملعب", null, 31.0, "01001234567", "ExternalVenue.InvalidLocation")]
    [InlineData("ملعب", 0.0, 0.0, "01001234567", "ExternalVenue.InvalidLocation")]
    [InlineData("ملعب", 95.0, 31.0, "01001234567", "ExternalVenue.InvalidLocation")]
    [InlineData("ملعب", 30.0, 31.0, null, "ExternalVenue.InvalidPhone")]
    [InlineData("ملعب", 30.0, 31.0, "12345", "ExternalVenue.InvalidPhone")]
    [InlineData("ملعب", 30.0, 31.0, "01301234567", "ExternalVenue.InvalidPhone")]
    [InlineData("ملعب", 30.0, 31.0, "+966501234567", "ExternalVenue.InvalidPhone")]
    [InlineData("ملعب", 30.0, 31.0, "0100abc4567", "ExternalVenue.InvalidPhone")]
    public void Create_rejects_an_incomplete_venue(string name, double? lat, double? lng, string? phone, string code)
    {
        ExternalVenue.Create(name, lat, lng, phone).Error.Code.Should().Be(code);
    }

    [Fact]
    public void A_challenge_cannot_name_both_a_Malabak_venue_and_an_external_one()
    {
        var venue = ExternalVenue.Create("ملعب", 30, 31, "01001234567").Value;

        var result = TeamChallenge.Create(Guid.NewGuid(), _teamA, _teamB, _captainA, _clock.UtcNow.AddDays(1), _clock.UtcNow,
            proposedVenueId: Guid.NewGuid(), externalVenue: venue);

        result.Error.Code.Should().Be("ExternalVenue.VenueConflict");
    }

    [Fact]
    public void A_counter_offer_without_a_venue_keeps_the_venue_and_one_with_a_venue_replaces_it()
    {
        var helwan = ExternalVenue.Create("ملعب حلوان", 29.84, 31.30, "01001234567").Value;
        var challenge = TeamChallenge.Create(Guid.NewGuid(), _teamA, _teamB, _captainA, _clock.UtcNow.AddDays(1), _clock.UtcNow,
            externalVenue: helwan).Value;

        challenge.CounterPropose(_teamB, _captainB, _clock.UtcNow.AddDays(2), _clock.UtcNow).IsSuccess.Should().BeTrue();
        challenge.ProposedExternalVenue.Should().Be(helwan);

        var malabakVenue = Guid.NewGuid();
        challenge.CounterPropose(_teamA, _captainA, _clock.UtcNow.AddDays(3), _clock.UtcNow,
            newProposedVenueId: malabakVenue, newProposedVenueName: "ملعب على ملعبك").IsSuccess.Should().BeTrue();
        challenge.ProposedExternalVenue.Should().BeNull();
        challenge.ProposedVenueId.Should().Be(malabakVenue);
        challenge.ProposedVenuePhone.Should().BeNull();
    }

    [Fact]
    public async Task Sending_with_an_invalid_external_venue_fails_without_savingAsync()
    {
        await using var db = CreateDb();
        var handler = new SendChallengeHandler(db, Teams(), new FakeNotifications(), _clock);

        var result = await handler.HandleAsync(Send(_helwanPitch with { PhoneNumber = "123" }));

        result.Error.Code.Should().Be("ExternalVenue.InvalidPhone");
        (await db.TeamChallenges.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Accepting_a_challenge_at_an_external_venue_schedules_a_match_waiting_for_a_bookingAsync()
    {
        await using var db = CreateDb();
        var teams = Teams();
        var sent = await new SendChallengeHandler(db, teams, new FakeNotifications(), _clock).HandleAsync(Send(_helwanPitch));
        sent.Value.ProposedExternalVenue!.PhoneNumber.Should().Be("0225551234");
        sent.Value.ProposedVenueName.Should().Be(_helwanPitch.Name);

        var accepted = await new RespondToChallengeHandler(db, teams, new FakeNotifications(), _clock)
            .HandleAsync(new RespondToChallengeCommand(sent.Value.Id, _teamB, _captainB, ChallengeResponseAction.Accept));

        accepted.IsSuccess.Should().BeTrue();
        var match = await db.Matches.SingleAsync();
        match.ExternalVenue.Should().Be(new ExternalVenue(_helwanPitch.Name!, 29.8414, 31.3008, "0225551234"));
        match.VenueBookingStatus.Should().Be(VenueBookingStatus.Pending);
    }

    [Fact]
    public async Task Any_member_of_either_team_confirms_the_booking_and_the_captains_hear_about_itAsync()
    {
        await using var db = CreateDb();
        var match = await SeedExternalMatchAsync(db);
        var notifications = new FakeNotifications();
        var handler = new UpdateVenueBookingHandler(db, Teams(), Members(), notifications, _clock);

        var result = await handler.HandleAsync(new UpdateVenueBookingCommand(match.Id, _teamB, _memberB, Booked: true));

        result.IsSuccess.Should().BeTrue();
        result.Value.VenueBookingStatus.Should().Be(nameof(VenueBookingStatus.Confirmed));
        result.Value.VenueBookedByTeamId.Should().Be(_teamB);
        notifications.Published.Select(n => n.UserId).Should().BeEquivalentTo([_captainA, _captainB]);
        notifications.Published.Should().OnlyContain(n => n.Type == NotificationTypes.MatchVenueBooked
            && n.Data["matchDate"] == "2026-12-09 20:00");

        var again = await handler.HandleAsync(new UpdateVenueBookingCommand(match.Id, _teamA, _captainA, Booked: true));
        again.Error.Code.Should().Be("ExternalVenue.AlreadyConfirmed");
    }

    [Fact]
    public async Task Reopening_a_booking_puts_it_back_to_pending_and_skips_the_member_who_did_itAsync()
    {
        await using var db = CreateDb();
        var match = await SeedExternalMatchAsync(db);
        var notifications = new FakeNotifications();
        var handler = new UpdateVenueBookingHandler(db, Teams(), Members(), notifications, _clock);
        await handler.HandleAsync(new UpdateVenueBookingCommand(match.Id, _teamA, _captainA, Booked: true));
        notifications.Published.Clear();

        var result = await handler.HandleAsync(new UpdateVenueBookingCommand(match.Id, _teamA, _captainA, Booked: false));

        result.Value.VenueBookingStatus.Should().Be(nameof(VenueBookingStatus.Pending));
        result.Value.VenueBookedByTeamId.Should().BeNull();
        notifications.Published.Should().ContainSingle(n => n.UserId == _captainB && n.Type == NotificationTypes.MatchVenueBookingReopened);
    }

    [Fact]
    public async Task Someone_outside_both_teams_cannot_touch_the_bookingAsync()
    {
        await using var db = CreateDb();
        var match = await SeedExternalMatchAsync(db);
        var handler = new UpdateVenueBookingHandler(db, Teams(), Members(), new FakeNotifications(), _clock);

        var stranger = await handler.HandleAsync(new UpdateVenueBookingCommand(match.Id, _teamA, _stranger, Booked: true));
        var otherTeam = Guid.NewGuid();
        var members = Members();
        members.Add(otherTeam, _stranger);
        var wrongTeam = await new UpdateVenueBookingHandler(db, Teams(), members, new FakeNotifications(), _clock)
            .HandleAsync(new UpdateVenueBookingCommand(match.Id, otherTeam, _stranger, Booked: true));

        stranger.Error.Code.Should().Be("ExternalVenue.NotTeamMember");
        wrongTeam.Error.Code.Should().Be("ExternalVenue.NotTeamMember");
        (await db.Matches.SingleAsync()).VenueBookingStatus.Should().Be(VenueBookingStatus.Pending);
    }

    [Fact]
    public async Task A_match_at_a_Malabak_venue_has_nothing_to_confirmAsync()
    {
        await using var db = CreateDb();
        var match = Match.Schedule(null, _teamA, _teamB, _clock.UtcNow.AddDays(2), 60, Guid.NewGuid(), Guid.NewGuid(), "ملعب على ملعبك",
            null, null, _clock.UtcNow).Value;
        db.Matches.Add(match);
        await db.SaveChangesAsync();

        var result = await new UpdateVenueBookingHandler(db, Teams(), Members(), new FakeNotifications(), _clock)
            .HandleAsync(new UpdateVenueBookingCommand(match.Id, _teamA, _captainA, Booked: true));

        result.Error.Code.Should().Be("ExternalVenue.NotExternal");
        match.VenueBookingStatus.Should().Be(VenueBookingStatus.NotRequired);
    }

    [Fact]
    public async Task Only_the_two_teams_see_where_the_external_venue_is_and_its_numberAsync()
    {
        await using var db = CreateDb();
        var match = await SeedExternalMatchAsync(db);
        var byId = new GetMatchByIdHandler(db, Teams(), Members());
        var upcoming = new GetUpcomingMatchesHandler(db, Teams(), _clock, Members());

        var forMember = await byId.HandleAsync(new GetMatchByIdQuery(match.Id, _memberB));
        var forStranger = await byId.HandleAsync(new GetMatchByIdQuery(match.Id, _stranger));
        var anonymous = await byId.HandleAsync(new GetMatchByIdQuery(match.Id));
        var listForStranger = await upcoming.HandleAsync(new GetUpcomingMatchesQuery(ViewerPlayerId: _stranger));

        forMember.Value.ExternalVenue!.PhoneNumber.Should().Be("0225551234");
        foreach (var dto in new[] { forStranger.Value, anonymous.Value, listForStranger.Value.Items.Single() })
        {
            dto.IsExternalVenue.Should().BeTrue();
            dto.VenueName.Should().Be(_helwanPitch.Name);
            dto.ExternalVenue.Should().BeNull();
        }
    }

    [Fact]
    public void Every_venue_booking_notification_has_a_template_that_opens_the_match()
    {
        foreach (var type in new[] { NotificationTypes.MatchVenueBooked, NotificationTypes.MatchVenueBookingReopened })
        {
            var data = new Dictionary<string, string> { ["teamName"] = "الصقور", ["venueName"] = "ملعب", ["matchDate"] = "2026-12-09 20:00", ["matchId"] = Guid.NewGuid().ToString("D") };
            NotificationCatalog.TryGet(type, out var template).Should().BeTrue();
            template.DeepLink(data).Should().NotBeNullOrEmpty();
        }
    }

    private SendChallengeCommand Send(ExternalVenueRequest venue) =>
        new(_teamA, _teamB, _captainA, _clock.UtcNow.AddDays(2), 60, null, null, null, null, venue);

    private async Task<Match> SeedExternalMatchAsync(MatchesDbContext db)
    {
        var venue = ExternalVenue.Create(_helwanPitch.Name, _helwanPitch.Latitude, _helwanPitch.Longitude, _helwanPitch.PhoneNumber).Value;
        // 18:00 UTC on 9 December is 20:00 in Cairo.
        var match = Match.Schedule(null, _teamA, _teamB, new DateTime(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc), 60, null, null, null, null, null,
            _clock.UtcNow, venue).Value;
        db.Matches.Add(match);
        await db.SaveChangesAsync();
        return match;
    }

    private static MatchesDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MatchesDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private FakeTeams Teams() => new([(_teamA, "الصقور", _captainA), (_teamB, "النسور", _captainB)]);

    private FakeMembers Members()
    {
        var members = new FakeMembers();
        members.Add(_teamA, _captainA);
        members.Add(_teamB, _captainB);
        members.Add(_teamB, _memberB);
        return members;
    }

    private sealed class FakeTeams((Guid Id, string Name, Guid CaptainId)[] teams) : ITeamCaptaincyChecker
    {
        public Task<bool> IsCaptainOrViceCaptainAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Any(t => t.Id == teamId && t.CaptainId == playerId));

        public Task<Guid?> GetCaptainPlayerIdAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Where(t => t.Id == teamId).Select(t => (Guid?)t.CaptainId).FirstOrDefault());

        public Task<string?> GetTeamNameAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Where(t => t.Id == teamId).Select(t => t.Name).FirstOrDefault());

        public Task<bool> CanBeChallengedAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(teams.Any(t => t.Id == teamId));
    }

    private sealed class FakeMembers : ITeamMembershipChecker
    {
        private readonly List<(Guid TeamId, Guid PlayerId)> _members = [];

        public void Add(Guid teamId, Guid playerId) => _members.Add((teamId, playerId));

        public Task<bool> IsActiveMemberAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_members.Contains((teamId, playerId)));

        public Task<IReadOnlySet<Guid>> GetActiveTeamIdsAsync(Guid playerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(_members.Where(m => m.PlayerId == playerId).Select(m => m.TeamId).ToHashSet());
    }

    private sealed class FakeNotifications : INotificationPublisher
    {
        public List<NotificationRequest> Published { get; } = [];

        public Task PublishAsync(NotificationRequest request, CancellationToken cancellationToken = default)
        {
            Published.Add(request);
            return Task.CompletedTask;
        }
    }
}
