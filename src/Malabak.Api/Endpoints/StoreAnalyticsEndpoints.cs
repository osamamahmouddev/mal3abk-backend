using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Marketing;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public static class StoreAnalyticsEndpoints
{
    public static void MapStoreAnalyticsEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        app.MapGet("/api/v{version:apiVersion}/admin/analytics/stores", async (
                [FromQuery] int? days,
                HttpContext http,
                StoreAnalyticsService stores,
                CancellationToken ct) =>
            {
                AdminResults.NoStore(http);
                return Results.Ok(await stores.GetSummaryAsync(days ?? 30, ct));
            })
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .RequireAuthorization(Permissions.AdminSettingsManage)
            .Produces<StoreAnalyticsDto>()
            .WithTags("Admin Analytics")
            .WithName("AdminStoreAnalytics")
            .WithSummary("App download and active device metrics from Google Play and App Store");
    }
}
