using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Audit;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Modules.Notifications.Application.Campaigns;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public static class NotificationCampaignEndpoints
{
    public static void MapNotificationCampaignEndpoints(this IEndpointRouteBuilder app, ApiVersionSet versions)
    {
        var group = app.MapGroup("/api/v{version:apiVersion}/admin/notification-campaigns")
            .WithApiVersionSet(versions).MapToApiVersion(1, 0).WithTags("Admin Notification Campaigns")
            .RequireAuthorization(Permissions.AdminMarketingManage).AddEndpointFilter<AdminIpAllowlistFilter>();
        group.MapGet("", async ([FromQuery] int? page, HttpContext http, CampaignService service, CancellationToken ct) =>
        { http.Response.Headers.CacheControl = "no-store"; return Results.Ok(await service.ListAsync(page ?? 1, ct)); })
            .Produces<CampaignPage>().WithName("ListNotificationCampaigns");
        group.MapPost("", async (CampaignInput input, CampaignService service, CancellationToken ct) => From(await service.SaveAsync(null, input, ct)))
            .Produces<CampaignDto>().WithName("CreateNotificationCampaign").Audited("notification_campaign.created", "NotificationCampaign");
        group.MapPut("/{id:guid}", async (Guid id, CampaignInput input, CampaignService service, CancellationToken ct) => From(await service.SaveAsync(id, input, ct)))
            .Produces<CampaignDto>().WithName("UpdateNotificationCampaign").Audited("notification_campaign.updated", "NotificationCampaign");
        group.MapPost("/{id:guid}/pause", async (Guid id, CampaignAction input, CampaignService service, CancellationToken ct) => From(await service.ActionAsync(id, input.Version, "pause", null, ct)))
            .Produces<CampaignDto>().WithName("PauseNotificationCampaign").Audited("notification_campaign.paused", "NotificationCampaign");
        group.MapDelete("/{id:guid}", async (Guid id, [FromQuery] long expectedVersion, CampaignService service, CancellationToken ct) => From(await service.ActionAsync(id, expectedVersion, "delete", null, ct)))
            .Produces<CampaignDto>().WithName("DeleteNotificationCampaign").Audited("notification_campaign.deleted", "NotificationCampaign");
        group.MapPost("/{id:guid}/messages", async (Guid id, CampaignMessageInput input, CampaignService service, CancellationToken ct) => From(await service.MessageAsync(id, null, input, ct)))
            .Produces<CampaignDto>().WithName("AddCampaignMessage").Audited("notification_campaign.message_added", "NotificationCampaign");
        group.MapPut("/{id:guid}/messages/{messageId:guid}", async (Guid id, Guid messageId, CampaignMessageInput input, CampaignService service, CancellationToken ct) => From(await service.MessageAsync(id, messageId, input, ct)))
            .Produces<CampaignDto>().WithName("UpdateCampaignMessage").Audited("notification_campaign.message_updated", "NotificationCampaign");
        group.MapDelete("/{id:guid}/messages/{messageId:guid}", async (Guid id, Guid messageId, [FromQuery] long expectedVersion, CampaignService service, CancellationToken ct) => From(await service.ActionAsync(id, expectedVersion, "delete-message", messageId, ct)))
            .Produces<CampaignDto>().WithName("DeleteCampaignMessage").Audited("notification_campaign.message_deleted", "NotificationCampaign");
        group.MapPost("/{id:guid}/send-now", async (Guid id, CampaignSendInput input, CampaignService service, CancellationToken ct) => From(await service.SendNowAsync(id, input, ct)))
            .Produces<CampaignRunDto>().WithName("SendCampaignNow").Audited("notification_campaign.sent_now", "NotificationCampaign");
        group.MapGet("/{id:guid}/runs", async (Guid id, [FromQuery] int? page, HttpContext http, CampaignService service, CancellationToken ct) =>
        { http.Response.Headers.CacheControl = "no-store"; return Results.Ok(await service.RunsAsync(id, page ?? 1, ct)); })
            .Produces<CampaignRunPage>().WithName("ListCampaignRuns");
    }
    private static IResult From<T>(Result<T> result) => result.IsSuccess ? Results.Ok(result.Value) : Results.Problem(
        title: result.Error.Code, detail: result.Error.Description,
        statusCode: result.Error.Type switch { ErrorType.NotFound => 404, ErrorType.Conflict => 409, ErrorType.Validation => 400, _ => 500 },
        extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
}
