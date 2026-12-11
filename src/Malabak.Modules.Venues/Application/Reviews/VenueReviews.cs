using Malabak.Modules.Venues.Domain;
using Malabak.Modules.Venues.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Venues.Application.Reviews;

/// <summary>A played booking the player can still rate.</summary>
public sealed record ReviewPromptDto(Guid BookingId, Guid VenueId, string VenueName, string? CoverPhotoUrl, DateTime PlayedAtUtc, DateTime ReviewableUntilUtc);

/// <summary>What the player can rate now, and how many bookings they played in all (for the app rating prompt).</summary>
public sealed record ReviewPromptsDto(IReadOnlyList<ReviewPromptDto> Items, int PlayedCount);

public sealed record SubmitVenueReviewInput(Guid BookingId, int Rating, IReadOnlyList<string>? Tags, string? Comment);

public sealed record MyVenueReviewDto(Guid Id, Guid VenueId, Guid BookingId, int Rating, IReadOnlyList<string> Tags, string? Comment, string Status, DateTime CreatedAtUtc);

/// <summary>A published review as anyone sees it: the player's first name only.</summary>
public sealed record PublicVenueReviewDto(
    Guid Id, int Rating, IReadOnlyList<string> Tags, string? Comment, string PlayerName, DateTime PlayedAtUtc, DateTime CreatedAtUtc,
    string? OwnerReply, DateTime? OwnerRepliedAtUtc);

public sealed record VenueRatingSummary(double? Average, int Count, IReadOnlyList<int> Distribution);

public sealed record PublicVenueReviewPage(VenueRatingSummary Summary, IReadOnlyList<PublicVenueReviewDto> Items, int Page, int PageSize, int Total);

/// <summary>A review as staff see it when moderating.</summary>
public sealed record AdminVenueReviewDto(
    Guid Id, Guid VenueId, string VenueName, Guid PlayerId, string PlayerName, int Rating, IReadOnlyList<string> Tags, string? Comment,
    string Status, string? RejectionReason, DateTime PlayedAtUtc, DateTime CreatedAtUtc, DateTime? ModeratedAtUtc, string? OwnerReply);

public sealed record AdminVenueReviewPage(IReadOnlyList<AdminVenueReviewDto> Items, int Page, int PageSize, int Total, int PendingCount);

/// <summary>The venue's own reviews: published ones it can answer, and how many wait for staff.</summary>
public sealed record OwnerVenueReviewPage(VenueRatingSummary Summary, IReadOnlyList<PublicVenueReviewDto> Items, int Page, int PageSize, int Total, int PendingCount);

/// <summary>
/// Ratings of venues by players who played there. A review is hidden until staff publish it, so the venue cannot bury
/// bad ones and staff can drop abuse; the venue answers published reviews. Ratings in search and on the venue page
/// count published reviews only.
/// </summary>
public sealed class VenueReviews
{
    public const int MaxPageSize = 50;

    private readonly VenuesDbContext _dbContext;
    private readonly IPlayedBookingsReader _played;
    private readonly IUserAccountsContract _users;
    private readonly IAuditLog _audit;
    private readonly IClock _clock;

    public VenueReviews(VenuesDbContext dbContext, IPlayedBookingsReader played, IUserAccountsContract users, IAuditLog audit, IClock clock)
    {
        _dbContext = dbContext;
        _played = played;
        _users = users;
        _audit = audit;
        _clock = clock;
    }

    public async Task<ReviewPromptsDto> GetPromptsAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var played = await _played.GetPlayedSinceAsync(playerId, now - VenueReview.ReviewWindow, now, cancellationToken);
        var count = await _played.CountPlayedAsync(playerId, now, cancellationToken);
        if (played.Count == 0)
        {
            return new ReviewPromptsDto([], count);
        }

        var bookingIds = played.Select(p => p.BookingId).ToList();
        var reviewed = await _dbContext.VenueReviews.AsNoTracking()
            .Where(r => bookingIds.Contains(r.BookingId))
            .Select(r => r.BookingId)
            .ToListAsync(cancellationToken);
        var open = played.Where(p => !reviewed.Contains(p.BookingId)).ToList();
        var venueIds = open.Select(p => p.VenueId).Distinct().ToList();
        var venues = await _dbContext.Venues.AsNoTracking()
            .Where(v => venueIds.Contains(v.Id))
            .Select(v => new { v.Id, v.Name, v.Photos })
            .ToDictionaryAsync(v => v.Id, cancellationToken);

        var items = open
            .Where(p => venues.ContainsKey(p.VenueId))
            .Select(p => new ReviewPromptDto(p.BookingId, p.VenueId, venues[p.VenueId].Name, venues[p.VenueId].Photos.FirstOrDefault(),
                p.StartUtc, p.EndUtc + VenueReview.ReviewWindow))
            .ToList();
        return new ReviewPromptsDto(items, count);
    }

    public async Task<Result<MyVenueReviewDto>> SubmitAsync(Guid playerId, Guid venueId, SubmitVenueReviewInput input, CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var booking = await _played.GetAsync(input.BookingId, now, cancellationToken);
        if (booking is null || booking.PlayerId != playerId || booking.VenueId != venueId)
        {
            return Result.Failure<MyVenueReviewDto>(VenueReviewErrors.NotPlayed);
        }

        if (booking.EndUtc + VenueReview.ReviewWindow < now)
        {
            return Result.Failure<MyVenueReviewDto>(VenueReviewErrors.WindowClosed);
        }

        if (await _dbContext.VenueReviews.AnyAsync(r => r.BookingId == input.BookingId, cancellationToken))
        {
            return Result.Failure<MyVenueReviewDto>(VenueReviewErrors.AlreadyReviewed);
        }

        var created = VenueReview.Create(venueId, input.BookingId, playerId, booking.StartUtc, input.Rating, input.Tags, input.Comment, now);
        if (created.IsFailure)
        {
            return Result.Failure<MyVenueReviewDto>(created.Error);
        }

        var review = created.Value;
        _dbContext.VenueReviews.Add(review);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two taps at once: the unique booking index keeps a single review.
            return Result.Failure<MyVenueReviewDto>(VenueReviewErrors.AlreadyReviewed);
        }

        return Result.Success(Mine(review));
    }

    public async Task<PublicVenueReviewPage> GetPublishedAsync(Guid venueId, int? page, int? pageSize, CancellationToken cancellationToken = default)
    {
        var (number, size) = Paging(page, pageSize);
        var published = _dbContext.VenueReviews.AsNoTracking().Where(r => r.VenueId == venueId && r.Status == VenueReviewStatus.Published);
        var total = await published.CountAsync(cancellationToken);
        var rows = await published.OrderByDescending(r => r.CreatedAtUtc).Skip((number - 1) * size).Take(size).ToListAsync(cancellationToken);
        var names = await FirstNamesAsync(rows.Select(r => r.PlayerId), cancellationToken);
        return new PublicVenueReviewPage(await SummaryAsync(venueId, cancellationToken), rows.Select(r => Public(r, names)).ToList(), number, size, total);
    }

    public async Task<OwnerVenueReviewPage> GetForVenueAsync(Guid venueId, int? page, int? pageSize, CancellationToken cancellationToken = default)
    {
        var published = await GetPublishedAsync(venueId, page, pageSize, cancellationToken);
        var pending = await _dbContext.VenueReviews.CountAsync(r => r.VenueId == venueId && r.Status == VenueReviewStatus.Pending, cancellationToken);
        return new OwnerVenueReviewPage(published.Summary, published.Items, published.Page, published.PageSize, published.Total, pending);
    }

    public async Task<Result<PublicVenueReviewDto>> ReplyAsync(Guid venueId, Guid reviewId, Guid userId, string? reply, CancellationToken cancellationToken = default)
    {
        var review = await _dbContext.VenueReviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.VenueId == venueId, cancellationToken);
        if (review is null)
        {
            return Result.Failure<PublicVenueReviewDto>(VenueReviewErrors.NotFound);
        }

        var result = review.Reply(userId, reply, _clock.UtcNow);
        if (result.IsFailure)
        {
            return Result.Failure<PublicVenueReviewDto>(result.Error);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry("venue.review.replied", nameof(VenueReview), review.Id.ToString("D"), userId, AuditActorType.User,
            After: new { review.VenueId, HasReply = review.OwnerReply is not null }), cancellationToken);
        return Result.Success(Public(review, await FirstNamesAsync([review.PlayerId], cancellationToken)));
    }

    public async Task<AdminVenueReviewPage> ListForModerationAsync(VenueReviewStatus? status, int? page, int? pageSize, CancellationToken cancellationToken = default)
    {
        var (number, size) = Paging(page, pageSize);
        var wanted = status ?? VenueReviewStatus.Pending;
        var query = _dbContext.VenueReviews.AsNoTracking().Where(r => r.Status == wanted);
        var total = await query.CountAsync(cancellationToken);
        // Oldest first while waiting, so nobody waits long; latest first once decided.
        var ordered = wanted == VenueReviewStatus.Pending ? query.OrderBy(r => r.CreatedAtUtc) : query.OrderByDescending(r => r.ModeratedAtUtc);
        var rows = await ordered.Skip((number - 1) * size).Take(size).ToListAsync(cancellationToken);
        var pendingCount = wanted == VenueReviewStatus.Pending
            ? total
            : await _dbContext.VenueReviews.CountAsync(r => r.Status == VenueReviewStatus.Pending, cancellationToken);
        return new AdminVenueReviewPage(await AdminDtosAsync(rows, cancellationToken), number, size, total, pendingCount);
    }

    public Task<Result<AdminVenueReviewDto>> PublishAsync(Guid reviewId, Guid staffId, CancellationToken cancellationToken = default) =>
        ModerateAsync(reviewId, staffId, "admin.review.published", null, (r, now) => r.Publish(staffId, now), cancellationToken);

    public Task<Result<AdminVenueReviewDto>> RejectAsync(Guid reviewId, Guid staffId, string? reason, CancellationToken cancellationToken = default) =>
        ModerateAsync(reviewId, staffId, "admin.review.rejected", reason, (r, now) => r.Reject(staffId, reason, now), cancellationToken);

    /// <summary>Average and count of published reviews per venue, for search cards.</summary>
    public static async Task<Dictionary<Guid, (double Average, int Count)>> RatingsAsync(
        VenuesDbContext db, IReadOnlyCollection<Guid> venueIds, CancellationToken cancellationToken)
    {
        var rows = await db.VenueReviews.AsNoTracking()
            .Where(r => venueIds.Contains(r.VenueId) && r.Status == VenueReviewStatus.Published)
            .GroupBy(r => r.VenueId)
            .Select(g => new { VenueId = g.Key, Average = g.Average(r => (double)r.Rating), Count = g.Count() })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.VenueId, r => (Math.Round(r.Average, 1), r.Count));
    }

    private async Task<Result<AdminVenueReviewDto>> ModerateAsync(
        Guid reviewId, Guid staffId, string action, string? reason, Func<VenueReview, DateTime, Result> change, CancellationToken cancellationToken)
    {
        var review = await _dbContext.VenueReviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken);
        if (review is null)
        {
            return Result.Failure<AdminVenueReviewDto>(VenueReviewErrors.NotFound);
        }

        var before = review.Status.ToString();
        var result = change(review, _clock.UtcNow);
        if (result.IsFailure)
        {
            return Result.Failure<AdminVenueReviewDto>(result.Error);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry(action, nameof(VenueReview), review.Id.ToString("D"), staffId, AuditActorType.Admin,
            Before: new { Status = before }, After: new { Status = review.Status.ToString(), review.VenueId }, Reason: reason), cancellationToken);
        return Result.Success((await AdminDtosAsync([review], cancellationToken))[0]);
    }

    private async Task<VenueRatingSummary> SummaryAsync(Guid venueId, CancellationToken cancellationToken)
    {
        var counts = await _dbContext.VenueReviews.AsNoTracking()
            .Where(r => r.VenueId == venueId && r.Status == VenueReviewStatus.Published)
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var distribution = Enumerable.Range(VenueReview.MinRating, VenueReview.MaxRating)
            .Select(stars => counts.FirstOrDefault(c => c.Rating == stars)?.Count ?? 0)
            .ToList();
        var total = distribution.Sum();
        double? average = total == 0 ? null : Math.Round(counts.Sum(c => c.Rating * c.Count) / (double)total, 1);
        return new VenueRatingSummary(average, total, distribution);
    }

    private async Task<IReadOnlyList<AdminVenueReviewDto>> AdminDtosAsync(IReadOnlyList<VenueReview> rows, CancellationToken cancellationToken)
    {
        var venueIds = rows.Select(r => r.VenueId).Distinct().ToList();
        var venues = await _dbContext.Venues.AsNoTracking().IgnoreQueryFilters()
            .Where(v => venueIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);
        var names = await _users.GetFullNamesAsync(rows.Select(r => r.PlayerId).Distinct().ToList(), cancellationToken);
        return rows.Select(r => new AdminVenueReviewDto(
            r.Id, r.VenueId, venues.GetValueOrDefault(r.VenueId) ?? "—", r.PlayerId, names.GetValueOrDefault(r.PlayerId) ?? "—", r.Rating, r.Tags,
            r.Comment, r.Status.ToString(), r.RejectionReason, r.PlayedAtUtc, r.CreatedAtUtc, r.ModeratedAtUtc, r.OwnerReply)).ToList();
    }

    private async Task<IReadOnlyDictionary<Guid, string>> FirstNamesAsync(IEnumerable<Guid> playerIds, CancellationToken cancellationToken)
    {
        var full = await _users.GetFullNamesAsync(playerIds.Distinct().ToList(), cancellationToken);
        return full.ToDictionary(kv => kv.Key, kv => kv.Value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty);
    }

    private static PublicVenueReviewDto Public(VenueReview r, IReadOnlyDictionary<Guid, string> names) =>
        new(r.Id, r.Rating, r.Tags, r.Comment, names.GetValueOrDefault(r.PlayerId) is { Length: > 0 } name ? name : "لاعب", r.PlayedAtUtc,
            r.CreatedAtUtc, r.OwnerReply, r.OwnerRepliedAtUtc);

    private static MyVenueReviewDto Mine(VenueReview r) =>
        new(r.Id, r.VenueId, r.BookingId, r.Rating, r.Tags, r.Comment, r.Status.ToString(), r.CreatedAtUtc);

    private static (int Page, int Size) Paging(int? page, int? pageSize) =>
        (Math.Max(page ?? 1, 1), Math.Clamp(pageSize ?? 20, 1, MaxPageSize));
}
