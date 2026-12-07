using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Security;
using Malabak.Modules.Venues.Application.Reviews;
using Malabak.Modules.Venues.Domain;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public sealed record SubmitVenueReviewRequest(Guid BookingId, int Rating, IReadOnlyList<string>? Tags, string? Comment);

public sealed record VenueReviewReplyRequest(string? Reply);

public sealed record RejectVenueReviewRequest(string? Reason);

/// <summary>
/// Venue reviews: players rate after playing, staff publish or reject, anyone reads published ones and the venue answers
/// them.
/// </summary>
public static class VenueReviewEndpoints
{
    public static void MapVenueReviewEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var me = app.MapGroup("/api/v{version:apiVersion}/me")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization()
            .WithTags("Venue Reviews");

        me.MapGet("/review-prompts", async (ClaimsPrincipal user, VenueReviews reviews, CancellationToken ct) =>
            Results.Ok(await reviews.GetPromptsAsync(user.GetUserId()!.Value, ct)))
        .Produces<ReviewPromptsDto>()
        .WithName("GetReviewPrompts")
        .WithSummary("Played bookings the player can still rate (14 days after the match) and how many they played in all");

        var venues = app.MapGroup("/api/v{version:apiVersion}/venues/{venueId:guid}")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .WithTags("Venue Reviews");

        venues.MapGet("/reviews", async (Guid venueId, [FromQuery] int? page, [FromQuery] int? pageSize, VenueReviews reviews, CancellationToken ct) =>
            Results.Ok(await reviews.GetPublishedAsync(venueId, page, pageSize, ct)))
        .AllowAnonymous()
        .RequireDistributedRateLimiting("public-reviews", permitLimit: 120, windowSeconds: 60)
        .Produces<PublicVenueReviewPage>()
        .WithName("GetVenueReviews")
        .WithSummary("Published reviews with the rating summary; players show by first name only");

        venues.MapPost("/reviews", async (Guid venueId, [FromBody] SubmitVenueReviewRequest request, ClaimsPrincipal user, VenueReviews reviews,
            CancellationToken ct) =>
        {
            var result = await reviews.SubmitAsync(user.GetUserId()!.Value, venueId,
                new SubmitVenueReviewInput(request.BookingId, request.Rating, request.Tags, request.Comment), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/venues/{venueId}/reviews", result.Value) : AdminResults.Problem(result.Error);
        })
        .RequireAuthorization()
        .RequireDistributedRateLimiting("submit-review", permitLimit: 10, windowSeconds: 60)
        .Produces<MyVenueReviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .WithName("SubmitVenueReview")
        .WithSummary("Rate a venue after playing a booking there; it shows once staff publish it");

        var manager = app.MapGroup("/api/v{version:apiVersion}/venue-manager/venues/{venueId:guid}")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.VenuesManage)
            .AddEndpointFilter<VenueTenantEndpointFilter>()
            .WithTags("Venue Reviews");

        manager.MapGet("/reviews", async (Guid venueId, [FromQuery] int? page, [FromQuery] int? pageSize, VenueReviews reviews, CancellationToken ct) =>
            Results.Ok(await reviews.GetForVenueAsync(venueId, page, pageSize, ct)))
        .AddEndpointFilter(new VenueAccessEndpointFilter(Permissions.VenueView))
        .Produces<OwnerVenueReviewPage>()
        .WithName("GetOwnVenueReviews")
        .WithSummary("The venue's published reviews and how many wait for staff review");

        manager.MapPost("/reviews/{reviewId:guid}/reply", async (Guid venueId, Guid reviewId, [FromBody] VenueReviewReplyRequest request,
            ClaimsPrincipal user, VenueReviews reviews, CancellationToken ct) =>
            AdminResults.From(await reviews.ReplyAsync(venueId, reviewId, user.GetUserId()!.Value, request.Reply, ct)))
        .AddEndpointFilter(new VenueAccessEndpointFilter(Permissions.VenueEdit))
        .RequireDistributedRateLimiting("review-reply", permitLimit: 30, windowSeconds: 60)
        .Produces<PublicVenueReviewDto>()
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .WithName("ReplyToVenueReview")
        .WithSummary("Answer a published review publicly; an empty reply removes it");

        var admin = app.MapGroup("/api/v{version:apiVersion}/admin")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.AdminVenuesApprove)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .WithTags("Admin Reviews");

        admin.MapGet("/reviews", async ([FromQuery] VenueReviewStatus? status, [FromQuery] int? page, [FromQuery] int? pageSize, HttpContext http,
            VenueReviews reviews, CancellationToken ct) =>
        {
            AdminResults.NoStore(http);
            return Results.Ok(await reviews.ListForModerationAsync(status, page, pageSize, ct));
        })
        .Produces<AdminVenueReviewPage>()
        .WithName("AdminListVenueReviews")
        .WithSummary("Reviews to moderate (pending, oldest first) or already published or rejected");

        admin.MapPost("/reviews/{reviewId:guid}/publish", async (Guid reviewId, ClaimsPrincipal user, VenueReviews reviews, CancellationToken ct) =>
            AdminResults.From(await reviews.PublishAsync(reviewId, user.GetUserId()!.Value, ct)))
        .Produces<AdminVenueReviewDto>()
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .WithName("AdminPublishVenueReview");

        admin.MapPost("/reviews/{reviewId:guid}/reject", async (Guid reviewId, [FromBody] RejectVenueReviewRequest request, ClaimsPrincipal user,
            VenueReviews reviews, CancellationToken ct) =>
            AdminResults.From(await reviews.RejectAsync(reviewId, user.GetUserId()!.Value, request.Reason, ct)))
        .Produces<AdminVenueReviewDto>()
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .WithName("AdminRejectVenueReview")
        .WithSummary("Reject a review with a reason (abuse, not about the venue); it is never shown");
    }
}
