using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Marketing;
using Malabak.Api.Infrastructure.Security;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

/// <summary>
/// First-party landing page analytics: the page posts anonymous behaviour events (no personal data, no cookies), and the
/// platform team reads where visitors stop, what they click and where they come from.
/// </summary>
public static class LandingAnalyticsEndpoints
{
    public static void MapLandingAnalyticsEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        app.MapPost("/api/v{version:apiVersion}/analytics/landing", async ([FromBody] LandingBatchInput batch, LandingAnalyticsService analytics,
                CancellationToken ct) =>
            {
                await analytics.RecordAsync(batch, ct);
                return Results.NoContent();
            })
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .AllowAnonymous()
            .RequireDistributedRateLimiting("landing-analytics", permitLimit: 60, windowSeconds: 60)
            .Produces(StatusCodes.Status204NoContent)
            .WithTags("Analytics")
            .WithName("RecordLandingEvents")
            .WithSummary("Anonymous landing page events (view, section, scroll, click, signup, leave); unknown events are dropped");

        app.MapGet("/api/v{version:apiVersion}/admin/analytics/landing", async ([FromQuery] int? days, HttpContext http,
                LandingAnalyticsService analytics, CancellationToken ct) =>
            {
                AdminResults.NoStore(http);
                return Results.Ok(await analytics.SummaryAsync(days ?? 7, ct));
            })
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .RequireAuthorization(Permissions.AdminSettingsManage)
            .Produces<LandingAnalyticsDto>()
            .WithTags("Admin Analytics")
            .WithName("AdminLandingAnalytics")
            .WithSummary("Visitors, sign-ups, sections reached and where visits stop, scroll depth, top clicks, sources, devices, per day");
    }
}
