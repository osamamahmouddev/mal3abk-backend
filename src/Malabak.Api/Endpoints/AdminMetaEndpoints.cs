using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Marketing;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Security;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

/// <summary>
/// The Meta (Facebook/Instagram ads) integration as the platform team sees it: whether the pixel and the Conversions API
/// are set up, what was sent lately, and a test event. The token itself is never returned.
/// </summary>
public static class AdminMetaEndpoints
{
    public static void MapAdminMetaEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var meta = app.MapGroup("/api/v{version:apiVersion}/admin/integrations/meta")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .RequireAuthorization(Permissions.AdminMarketingManage)
            .WithTags("Admin Integrations");

        meta.MapGet("", async (HttpContext http, MetaTracker tracker, CancellationToken ct) =>
            {
                AdminResults.NoStore(http);
                return Results.Ok(await tracker.StatusAsync(ct));
            })
            .Produces<MetaStatusDto>()
            .WithName("AdminMetaStatus")
            .WithSummary("Pixel id, whether the Conversions API token is set (never its value), the switch, and recent events");

        meta.MapPost("/test", async ([FromBody] MetaTestApiRequest request, MetaTracker tracker, CancellationToken ct) =>
                Results.Ok(await tracker.SendTestAsync(request.TestEventCode, ct)))
            .RequireDistributedRateLimiting("admin-meta-test", permitLimit: 10, windowSeconds: 60)
            .Produces<MetaTestResultDto>()
            .WithName("AdminMetaSendTest")
            .WithSummary("Send a test event with a Meta Events Manager test code; it shows under «Test events» and is not counted");
    }
}

public sealed record MetaTestApiRequest(string? TestEventCode);
