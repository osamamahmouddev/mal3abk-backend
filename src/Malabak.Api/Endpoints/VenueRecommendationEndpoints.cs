using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Security;
using Malabak.Modules.Identity.Application.VenueRecommendations;
using Malabak.Modules.Identity.Domain;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public sealed record VenueRecommendationApiRequest(
    string? VenueName,
    string? OwnerName,
    string? PhoneNumber,
    string? LocationDescription,
    string? LocationUrl,
    string? CompanyWebsite = null);

public sealed record VenueRecommendationStatusApiRequest(string? Status, string? Reason);

/// <summary>Public venue recommendations and the staff inbox for following them up.</summary>
public static class VenueRecommendationEndpoints
{
    public static void MapVenueRecommendationEndpoints(this IEndpointRouteBuilder app, ApiVersionSet versions)
    {
        app.MapPost("/api/v{version:apiVersion}/venue-recommendations", async (
                [FromBody] VenueRecommendationApiRequest request,
                VenueRecommendationService service,
                CancellationToken cancellationToken) =>
            {
                // Honeypot field for simple form bots; do not persist the submission.
                if (!string.IsNullOrWhiteSpace(request.CompanyWebsite))
                    return Results.Ok(new { message = "وصلنا ترشيحك، شكراً ليك." });

                var result = await service.CreateAsync(new VenueRecommendationInput(
                    request.VenueName, request.OwnerName, request.PhoneNumber, request.LocationDescription, request.LocationUrl), cancellationToken);
                return result.IsSuccess
                    ? Results.Created("/api/v1/venue-recommendations", new { message = "وصلنا ترشيحك، شكراً ليك." })
                    : Results.Problem(title: result.Error.Code, detail: result.Error.Description, statusCode: StatusCodes.Status400BadRequest);
            })
            .WithApiVersionSet(versions)
            .MapToApiVersion(1, 0)
            .AllowAnonymous()
            .RequireDistributedRateLimiting("public-venue-recommendations", permitLimit: 10, windowSeconds: 60, isSensitive: true)
            .Produces(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithTags("Venue Recommendations")
            .WithName("CreateVenueRecommendation")
            .WithSummary("Recommend a venue with a contact number and at least one way to locate it");

        var admin = app.MapGroup("/api/v{version:apiVersion}/admin/venue-recommendations")
            .WithApiVersionSet(versions)
            .MapToApiVersion(1, 0)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .RequireAuthorization(Permissions.AdminVenuesApprove)
            .WithTags("Admin Venue Recommendations");

        admin.MapGet("", async (
                [FromQuery] string? status,
                [FromQuery] int? page,
                [FromQuery] int? pageSize,
                HttpContext http,
                VenueRecommendationService service,
                CancellationToken cancellationToken) =>
            {
                AdminResults.NoStore(http);
                VenueRecommendationStatus? parsedStatus = null;
                if (!string.IsNullOrWhiteSpace(status))
                {
                    if (!Enum.TryParse<VenueRecommendationStatus>(status, ignoreCase: true, out var parsed))
                        return Results.Problem(title: "VenueRecommendation.InvalidStatus", detail: "اختار حالة صحيحة للترشيح.", statusCode: StatusCodes.Status400BadRequest);
                    parsedStatus = parsed;
                }

                var result = await service.ListAsync(parsedStatus, page ?? 1, pageSize ?? 50, cancellationToken);
                return AdminResults.From(result);
            })
            .Produces<VenueRecommendationPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithName("ListVenueRecommendations")
            .WithSummary("List public venue recommendations for staff follow-up");

        admin.MapPut("/{id:guid}/status", async (
                Guid id,
                [FromBody] VenueRecommendationStatusApiRequest request,
                ClaimsPrincipal user,
                VenueRecommendationService service,
                CancellationToken cancellationToken) =>
            {
                if (!Enum.TryParse<VenueRecommendationStatus>(request.Status, ignoreCase: true, out var status))
                    return Results.Problem(title: "VenueRecommendation.InvalidStatus", detail: "اختار حالة صحيحة للترشيح.", statusCode: StatusCodes.Status400BadRequest);

                return AdminResults.From(await service.SetStatusAsync(id, status, request.Reason, user.GetUserId()!.Value, cancellationToken));
            })
            .Produces<VenueRecommendationItem>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("UpdateVenueRecommendationStatus")
            .WithSummary("Update the follow-up status of a venue recommendation");
    }
}
