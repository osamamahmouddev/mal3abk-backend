using FluentAssertions;
using Malabak.Api.Infrastructure.Feedback;
using Malabak.Api.Infrastructure.Platform;
using Malabak.Modules.Venues.Application.Reviews;
using Malabak.Modules.Venues.Domain;
using Malabak.Modules.Venues.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>Players rate a venue after playing there; staff publish before anyone sees it; the venue answers.</summary>
public sealed class VenueReviewTests
{
    private static readonly DateTime _now = new(2026, 12, 7, 18, 0, 0, DateTimeKind.Utc);
    private readonly Guid _player = Guid.NewGuid();
    private readonly Guid _staff = Guid.NewGuid();
    private readonly FakeClock _clock = new(_now);
    private readonly Played _played = new();
    private readonly Audit _audit = new();

    [Fact]
    public async Task Prompts_list_played_bookings_from_the_last_14_days_not_yet_ratedAsync()
    {
        await using var db = NewDb();
        var venue = AddVenue(db, "ملعب النصر");
        var yesterday = Play(venue, _now.AddDays(-1));
        var lastWeek = Play(venue, _now.AddDays(-7));
        Play(venue, _now.AddDays(-20));
        _played.Upcoming.Add(new PlayedBooking(Guid.NewGuid(), venue, _player, _now.AddHours(2), _now.AddHours(3)));
        await db.SaveChangesAsync();
        await Reviews(db).SubmitAsync(_player, venue, new SubmitVenueReviewInput(lastWeek, 4, null, null));

        var prompts = await Reviews(db).GetPromptsAsync(_player);

        prompts.Items.Should().ContainSingle().Which.Should().Match<ReviewPromptDto>(p => p.BookingId == yesterday && p.VenueName == "ملعب النصر");
        prompts.Items[0].ReviewableUntilUtc.Should().Be(_now.AddDays(-1).AddHours(1).AddDays(14));
        prompts.PlayedCount.Should().Be(3);
    }

    [Fact]
    public async Task Only_the_player_who_played_the_booking_rates_it_once_within_the_windowAsync()
    {
        await using var db = NewDb();
        var venue = AddVenue(db, "ملعب النصر");
        var other = AddVenue(db, "ملعب تاني");
        var booking = Play(venue, _now.AddDays(-2));
        var old = Play(venue, _now.AddDays(-16));
        await db.SaveChangesAsync();
        var reviews = Reviews(db);

        (await reviews.SubmitAsync(Guid.NewGuid(), venue, new(booking, 5, null, null))).Error.Should().Be(VenueReviewErrors.NotPlayed);
        (await reviews.SubmitAsync(_player, other, new(booking, 5, null, null))).Error.Should().Be(VenueReviewErrors.NotPlayed);
        (await reviews.SubmitAsync(_player, venue, new(Guid.NewGuid(), 5, null, null))).Error.Should().Be(VenueReviewErrors.NotPlayed);
        (await reviews.SubmitAsync(_player, venue, new(old, 5, null, null))).Error.Should().Be(VenueReviewErrors.WindowClosed);
        (await reviews.SubmitAsync(_player, venue, new(booking, 6, null, null))).Error.Should().Be(VenueReviewErrors.InvalidRating);
        (await reviews.SubmitAsync(_player, venue, new(booking, 4, ["made_up"], null))).Error.Should().Be(VenueReviewErrors.InvalidTags);

        var first = await reviews.SubmitAsync(_player, venue, new(booking, 4, ["clean", "good_lighting"], "  حلو بس الأرضية محتاجة تتغير  "));
        var again = await reviews.SubmitAsync(_player, venue, new(booking, 5, null, null));

        first.Value.Status.Should().Be(nameof(VenueReviewStatus.Pending));
        first.Value.Comment.Should().Be("حلو بس الأرضية محتاجة تتغير");
        again.Error.Should().Be(VenueReviewErrors.AlreadyReviewed);
    }

    [Fact]
    public async Task A_review_shows_only_once_published_with_the_first_name_and_counts_in_the_ratingAsync()
    {
        await using var db = NewDb();
        var venue = AddVenue(db, "ملعب النصر");
        var reviews = Reviews(db);
        var five = await SubmitAsync(reviews, db, venue, 5);
        var three = await SubmitAsync(reviews, db, venue, 3);
        await SubmitAsync(reviews, db, venue, 1);

        (await reviews.GetPublishedAsync(venue, null, null)).Total.Should().Be(0);
        (await reviews.ListForModerationAsync(null, null, null)).PendingCount.Should().Be(3);

        (await reviews.PublishAsync(five, _staff)).IsSuccess.Should().BeTrue();
        (await reviews.PublishAsync(three, _staff)).IsSuccess.Should().BeTrue();
        var page = await reviews.GetPublishedAsync(venue, null, null);

        page.Total.Should().Be(2);
        page.Items.Should().OnlyContain(r => r.PlayerName == "كريم");
        page.Summary.Should().BeEquivalentTo(new VenueRatingSummary(4.0, 2, [0, 0, 1, 0, 1]));
        (await VenueReviews.RatingsAsync(db, [venue], default))[venue].Should().Be((4.0, 2));
        _audit.Entries.Should().Contain(e => e.Action == "admin.review.published");
    }

    [Fact]
    public async Task A_rejected_review_needs_a_reason_and_never_showsAsync()
    {
        await using var db = NewDb();
        var venue = AddVenue(db, "ملعب النصر");
        var reviews = Reviews(db);
        var review = await SubmitAsync(reviews, db, venue, 1);

        (await reviews.RejectAsync(review, _staff, "  ")).Error.Should().Be(VenueReviewErrors.ReasonRequired);
        var rejected = await reviews.RejectAsync(review, _staff, "شتايم");

        rejected.Value.Status.Should().Be(nameof(VenueReviewStatus.Rejected));
        (await reviews.GetPublishedAsync(venue, null, null)).Total.Should().Be(0);
        (await reviews.ListForModerationAsync(VenueReviewStatus.Rejected, null, null)).Items.Should().ContainSingle(r => r.RejectionReason == "شتايم");
    }

    [Fact]
    public async Task The_venue_answers_published_reviews_only_and_cannot_hide_themAsync()
    {
        await using var db = NewDb();
        var venue = AddVenue(db, "ملعب النصر");
        var reviews = Reviews(db);
        var pending = await SubmitAsync(reviews, db, venue, 2);
        var owner = Guid.NewGuid();

        (await reviews.ReplyAsync(venue, pending, owner, "شكرًا")).Error.Should().Be(VenueReviewErrors.NotPublished);
        await reviews.PublishAsync(pending, _staff);
        (await reviews.ReplyAsync(AddVenue(db, "تاني"), pending, owner, "x")).Error.Should().Be(VenueReviewErrors.NotFound);
        var replied = await reviews.ReplyAsync(venue, pending, owner, "  شكرًا، غيّرنا النجيلة  ");

        replied.Value.OwnerReply.Should().Be("شكرًا، غيّرنا النجيلة");
        var forVenue = await reviews.GetForVenueAsync(venue, null, null);
        forVenue.Items.Should().ContainSingle(r => r.OwnerReply == "شكرًا، غيّرنا النجيلة");
        forVenue.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task Reviews_leave_with_the_accountAsync()
    {
        await using var db = NewDb();
        var venue = AddVenue(db, "ملعب النصر");
        await SubmitAsync(Reviews(db), db, venue, 4);

        var export = await new VenueReviewsPersonalData(db).ExportAsync(_player);
        await new VenueReviewsPersonalData(db).EraseAsync(_player);

        export.Should().NotBeNull();
        (await db.VenueReviews.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task App_feedback_keeps_the_rating_and_suggestion_and_sums_them_up_for_staffAsync()
    {
        await using var db = new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var feedback = new AppFeedbackService(db, new Users(_player), _clock);

        (await feedback.SubmitAsync(_player, new(0, null, "ios", "1.1.1"))).Error.Should().Be(AppFeedbackErrors.InvalidRating);
        (await feedback.SubmitAsync(_player, new(5, null, "ios", "1.1.1"))).IsSuccess.Should().BeTrue();
        (await feedback.SubmitAsync(_player, new(2, "  الحجز بياخد وقت  ", "Android", "1.1.1"))).IsSuccess.Should().BeTrue();
        await feedback.SubmitAsync(_player, new(3, null, "blackberry", null));

        var all = await feedback.ListAsync(false, null, null);
        var suggestions = await feedback.ListAsync(true, null, null);

        all.Summary.Should().BeEquivalentTo(new AppFeedbackSummary(3.3, 3, [0, 1, 1, 0, 1], 1));
        all.Items.Select(i => i.Platform).Should().BeEquivalentTo("ios", "android", "unknown");
        suggestions.Items.Should().ContainSingle(i => i.Message == "الحجز بياخد وقت" && i.UserName == "كريم عادل");
    }

    private async Task<Guid> SubmitAsync(VenueReviews reviews, VenuesDbContext db, Guid venue, int rating)
    {
        var booking = Play(venue, _now.AddDays(-1));
        await db.SaveChangesAsync();
        return (await reviews.SubmitAsync(_player, venue, new(booking, rating, null, null))).Value.Id;
    }

    private Guid Play(Guid venue, DateTime startUtc)
    {
        var id = Guid.NewGuid();
        _played.Bookings.Add(new PlayedBooking(id, venue, _player, startUtc, startUtc.AddHours(1)));
        return id;
    }

    private VenueReviews Reviews(VenuesDbContext db) => new(db, _played, new Users(_player), _audit, _clock);

    private static Guid AddVenue(VenuesDbContext db, string name)
    {
        var venue = Venue.Create(Guid.NewGuid(), name, $"v-{Guid.NewGuid():N}", null, Guid.NewGuid(), "Addr", "القاهرة", "حلوان", 29.84, 31.3,
            "+201000000001", [], null, _now);
        db.Venues.Add(venue);
        return venue.Id;
    }

    private static VenuesDbContext NewDb() =>
        new(new DbContextOptionsBuilder<VenuesDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class Played : IPlayedBookingsReader
    {
        public List<PlayedBooking> Bookings { get; } = [];
        public List<PlayedBooking> Upcoming { get; } = [];

        public Task<PlayedBooking?> GetAsync(Guid bookingId, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(Bookings.FirstOrDefault(b => b.BookingId == bookingId && b.EndUtc <= nowUtc));

        public Task<IReadOnlyList<PlayedBooking>> GetPlayedSinceAsync(Guid playerId, DateTime sinceUtc, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PlayedBooking>>(Bookings.Where(b => b.PlayerId == playerId && b.EndUtc > sinceUtc && b.EndUtc <= nowUtc)
                .OrderByDescending(b => b.EndUtc).ToList());

        public Task<int> CountPlayedAsync(Guid playerId, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(Bookings.Count(b => b.PlayerId == playerId && b.EndUtc <= nowUtc));
    }

    private sealed class Users(Guid player) : IUserAccountsContract
    {
        public string? NormalizePhone(string phoneNumber) => phoneNumber;

        public Task<bool> MatchesContactAsync(Guid userId, string? email, string? normalizedPhone, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyDictionary<Guid, string>> GetFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(userIds.Where(id => id == player).ToDictionary(id => id, _ => "كريم عادل"));

        public Task GrantRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SendStaffInvitationAsync(string? email, string? normalizedPhone, string venueName, string role, string rawToken,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class Audit : IAuditLog
    {
        public List<AuditEntry> Entries { get; } = [];

        public Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }
}
