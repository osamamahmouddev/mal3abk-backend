using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Feedback;
using Malabak.Api.Infrastructure.Security;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public sealed record SubmitAppFeedbackRequest(int Rating, string? Message, string? Platform, string? AppVersion);

/// <summary>The app rating and suggestions players send, and the staff page that reads them.</summary>
public static class AppFeedbackEndpoints
{
    public static void MapAppFeedbackEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        app.MapPost("/api/v{version:apiVersion}/me/app-feedback", async ([FromBody] SubmitAppFeedbackRequest request, ClaimsPrincipal user,
                AppFeedbackService feedback, CancellationToken ct) =>
            AdminResults.From(await feedback.SubmitAsync(user.GetUserId()!.Value,
                new SubmitAppFeedbackInput(request.Rating, request.Message, request.Platform, request.AppVersion), ct)))
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization()
            .RequireDistributedRateLimiting("app-feedback", permitLimit: 5, windowSeconds: 3600)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithTags("App Feedback")
            .WithName("SubmitAppFeedback")
            .WithSummary("The player's rating of the app and, optionally, what to improve");

        app.MapGet("/api/v{version:apiVersion}/admin/app-feedback", async ([FromQuery] bool? withMessage, [FromQuery] int? page,
                [FromQuery] int? pageSize, HttpContext http, AppFeedbackService feedback, CancellationToken ct) =>
            {
                AdminResults.NoStore(http);
                return Results.Ok(await feedback.ListAsync(withMessage ?? false, page, pageSize, ct));
            })
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.AdminUsersView)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .Produces<AppFeedbackPage>()
            .WithTags("Admin App Feedback")
            .WithName("AdminListAppFeedback")
            .WithSummary("App ratings and suggestions, latest first, with the rating summary");
    }
}
