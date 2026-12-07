using Malabak.Modules.Venues.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Venues.Infrastructure.Configurations;

public sealed class VenueReviewConfiguration : IEntityTypeConfiguration<VenueReview>
{
    public void Configure(EntityTypeBuilder<VenueReview> builder)
    {
        builder.ToTable("venue_reviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(12);
        builder.Property(r => r.Comment).HasMaxLength(VenueReview.MaxCommentLength);
        builder.Property(r => r.OwnerReply).HasMaxLength(VenueReview.MaxReplyLength);
        builder.Property(r => r.RejectionReason).HasMaxLength(VenueReview.MaxReasonLength);
        builder.Property(r => r.Tags);

        // One review per played booking.
        builder.HasIndex(r => r.BookingId).IsUnique();
        builder.HasIndex(r => new { r.VenueId, r.Status, r.CreatedAtUtc });
        builder.HasIndex(r => new { r.Status, r.CreatedAtUtc });
        builder.HasIndex(r => r.PlayerId);
    }
}
