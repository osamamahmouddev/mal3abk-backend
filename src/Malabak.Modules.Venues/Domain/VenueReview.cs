using Malabak.SharedKernel;

namespace Malabak.Modules.Venues.Domain;

public enum VenueReviewStatus
{
    Pending = 0,
    Published = 1,
    Rejected = 2
}

/// <summary>
/// A player's rating of a venue after playing there, one per played booking. It stays hidden until staff publish it;
/// the venue can answer a published review but cannot hide it.
/// </summary>
public sealed class VenueReview
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxCommentLength = 500;
    public const int MaxReplyLength = 500;
    public const int MaxReasonLength = 300;
    public const int MaxTags = 5;

    /// <summary>How long after the match a player can still rate it.</summary>
    public static readonly TimeSpan ReviewWindow = TimeSpan.FromDays(14);

    /// <summary>Quick things a player can tick, good and bad.</summary>
    public static readonly IReadOnlySet<string> AllowedTags = new HashSet<string>(StringComparer.Ordinal)
    {
        "good_surface", "good_lighting", "clean", "friendly_staff", "on_time",
        "bad_surface", "poor_lighting", "not_clean", "rude_staff", "late_start",
    };

    private VenueReview()
    {
    }

    public Guid Id { get; private set; }
    public Guid VenueId { get; private set; }
    public Guid BookingId { get; private set; }
    public Guid PlayerId { get; private set; }
    public int Rating { get; private set; }
    public List<string> Tags { get; private set; } = [];
    public string? Comment { get; private set; }
    public VenueReviewStatus Status { get; private set; }
    public string? RejectionReason { get; private set; }
    public Guid? ModeratedByUserId { get; private set; }
    public DateTime? ModeratedAtUtc { get; private set; }
    public string? OwnerReply { get; private set; }
    public Guid? OwnerReplyByUserId { get; private set; }
    public DateTime? OwnerRepliedAtUtc { get; private set; }
    public DateTime PlayedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<VenueReview> Create(
        Guid venueId, Guid bookingId, Guid playerId, DateTime playedAtUtc, int rating, IEnumerable<string>? tags, string? comment,
        DateTime nowUtc)
    {
        if (rating is < MinRating or > MaxRating)
        {
            return Result.Failure<VenueReview>(VenueReviewErrors.InvalidRating);
        }

        var tagList = (tags ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (tagList.Count > MaxTags || tagList.Any(t => !AllowedTags.Contains(t)))
        {
            return Result.Failure<VenueReview>(VenueReviewErrors.InvalidTags);
        }

        var text = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (text is { Length: > MaxCommentLength })
        {
            return Result.Failure<VenueReview>(VenueReviewErrors.CommentTooLong);
        }

        return Result.Success(new VenueReview
        {
            Id = Guid.CreateVersion7(),
            VenueId = venueId,
            BookingId = bookingId,
            PlayerId = playerId,
            Rating = rating,
            Tags = tagList,
            Comment = text,
            Status = VenueReviewStatus.Pending,
            PlayedAtUtc = playedAtUtc,
            CreatedAtUtc = nowUtc,
        });
    }

    public Result Publish(Guid staffId, DateTime nowUtc)
    {
        if (Status == VenueReviewStatus.Published)
        {
            return Result.Failure(VenueReviewErrors.AlreadyModerated);
        }

        Status = VenueReviewStatus.Published;
        RejectionReason = null;
        ModeratedByUserId = staffId;
        ModeratedAtUtc = nowUtc;
        return Result.Success();
    }

    public Result Reject(Guid staffId, string? reason, DateTime nowUtc)
    {
        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxReasonLength)
        {
            return Result.Failure(VenueReviewErrors.ReasonRequired);
        }

        if (Status == VenueReviewStatus.Rejected)
        {
            return Result.Failure(VenueReviewErrors.AlreadyModerated);
        }

        Status = VenueReviewStatus.Rejected;
        RejectionReason = text;
        ModeratedByUserId = staffId;
        ModeratedAtUtc = nowUtc;
        return Result.Success();
    }

    /// <summary>The venue's public answer; an empty one removes it.</summary>
    public Result Reply(Guid userId, string? reply, DateTime nowUtc)
    {
        if (Status != VenueReviewStatus.Published)
        {
            return Result.Failure(VenueReviewErrors.NotPublished);
        }

        var text = string.IsNullOrWhiteSpace(reply) ? null : reply.Trim();
        if (text is { Length: > MaxReplyLength })
        {
            return Result.Failure(VenueReviewErrors.ReplyTooLong);
        }

        OwnerReply = text;
        OwnerReplyByUserId = text is null ? null : userId;
        OwnerRepliedAtUtc = text is null ? null : nowUtc;
        return Result.Success();
    }
}

public static class VenueReviewErrors
{
    public static readonly Error InvalidRating = Error.Validation("Review.InvalidRating", "Pick 1 to 5 stars.");
    public static readonly Error InvalidTags = Error.Validation("Review.InvalidTags", "Pick up to 5 of the listed points.");
    public static readonly Error CommentTooLong = Error.Validation("Review.CommentTooLong", "Keep the comment to 500 characters.");
    public static readonly Error ReplyTooLong = Error.Validation("Review.ReplyTooLong", "Keep the reply to 500 characters.");
    public static readonly Error ReasonRequired = Error.Validation("Review.ReasonRequired", "Say why the review is rejected.");
    public static readonly Error NotPlayed = Error.Forbidden("Review.NotPlayed", "You can rate a venue only after playing a booking there.");
    public static readonly Error WindowClosed = Error.Validation("Review.WindowClosed", "Ratings are open for 14 days after the match.");
    public static readonly Error AlreadyReviewed = Error.Conflict("Review.AlreadyReviewed", "You already rated this booking.");
    public static readonly Error AlreadyModerated = Error.Conflict("Review.AlreadyModerated", "The review is already in that state.");
    public static readonly Error NotPublished = Error.Validation("Review.NotPublished", "Only a published review can be answered.");
    public static readonly Error NotFound = Error.NotFound("Review.NotFound", "Review not found.");
}
