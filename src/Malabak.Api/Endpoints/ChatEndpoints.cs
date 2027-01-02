using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Security;
using Malabak.Modules.Community.Application;
using Malabak.Modules.Community.Infrastructure.Services;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public static class ChatEndpoints
{
    public static void MapChatEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var v1 = app.MapGroup("/api/v{version:apiVersion}")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization()
            .WithTags("Chat");

        v1.MapGet("/chat/global/messages", async (
            ClaimsPrincipal user,
            [FromQuery] DateTime? beforeUtc,
            [FromQuery] Guid? beforeId,
            [FromQuery] int? pageSize,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.GetGlobalMessagesAsync(user.GetUserId()!.Value, beforeUtc, beforeId, pageSize ?? 30, ct)))
            .WithName("GetGlobalChatMessages")
            .WithSummary("Get retained messages from the global chat");

        v1.MapGet("/chat/global/permissions", async (
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) => Results.Ok(await service.GetGlobalPermissionsAsync(user.GetUserId()!.Value, ct)))
            .WithName("GetGlobalChatPermissions")
            .WithSummary("Get the current user's global chat link-sharing permission");

        v1.MapPost("/chat/global/messages", async (
            ClaimsPrincipal user,
            [FromBody] SendChatMessageRequest request,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.SendGlobalMessageAsync(user.GetUserId()!.Value, request, ct), StatusCodes.Status201Created))
            .RequireDistributedRateLimiting("chat-message", permitLimit: 20, windowSeconds: 60)
            .WithName("SendGlobalChatMessage")
            .WithSummary("Send a text message to the global chat");

        v1.MapGet("/chat/global/mute", async (ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.GetGlobalMuteAsync(user.GetUserId()!.Value, ct)))
            .WithName("GetGlobalChatMute");

        v1.MapPut("/chat/global/mute", async (ClaimsPrincipal user, SetChatMuteRequest request, ChatService service, CancellationToken ct) =>
            ToResult(await service.SetGlobalMuteAsync(user.GetUserId()!.Value, request.MutedUntilUtc, ct)))
            .WithName("SetGlobalChatMute");

        v1.MapDelete("/chat/global/mute", async (ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.ClearGlobalMuteAsync(user.GetUserId()!.Value, ct), StatusCodes.Status204NoContent))
            .WithName("ClearGlobalChatMute");

        v1.MapGet("/teams/{teamId:guid}/chat/messages", async (
            Guid teamId,
            ClaimsPrincipal user,
            [FromQuery] DateTime? beforeUtc,
            [FromQuery] Guid? beforeId,
            [FromQuery] int? pageSize,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.GetTeamMessagesAsync(teamId, user.GetUserId()!.Value, beforeUtc, beforeId, pageSize ?? 30, ct)))
            .WithName("GetTeamChatMessages")
            .WithSummary("Get retained messages from a team chat");

        v1.MapPost("/teams/{teamId:guid}/chat/messages", async (
            Guid teamId,
            ClaimsPrincipal user,
            [FromBody] SendChatMessageRequest request,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.SendTeamMessageAsync(teamId, user.GetUserId()!.Value, request, ct), StatusCodes.Status201Created))
            .RequireAuthorization(Permissions.TeamsParticipate)
            .RequireDistributedRateLimiting("chat-message", permitLimit: 20, windowSeconds: 60)
            .WithName("SendTeamChatMessage")
            .WithSummary("Send a text message to a team chat");

        v1.MapGet("/teams/{teamId:guid}/chat-with/{otherTeamId:guid}", async (
            Guid teamId,
            Guid otherTeamId,
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.GetTeamDirectRoomAsync(teamId, otherTeamId, user.GetUserId()!.Value, ct)))
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithName("GetTeamDirectChatRoom")
            .WithSummary("Open the private captain chat between two teams");

        v1.MapGet("/teams/{teamId:guid}/chat-with/{otherTeamId:guid}/messages", async (
            Guid teamId,
            Guid otherTeamId,
            ClaimsPrincipal user,
            [FromQuery] DateTime? beforeUtc,
            [FromQuery] Guid? beforeId,
            [FromQuery] int? pageSize,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.GetTeamDirectMessagesAsync(
                teamId,
                otherTeamId,
                user.GetUserId()!.Value,
                beforeUtc,
                beforeId,
                pageSize ?? 30,
                ct)))
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithName("GetTeamDirectChatMessages")
            .WithSummary("Get retained messages from a private team-to-team chat");

        v1.MapPost("/teams/{teamId:guid}/chat-with/{otherTeamId:guid}/messages", async (
            Guid teamId,
            Guid otherTeamId,
            ClaimsPrincipal user,
            [FromBody] SendChatMessageRequest request,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.SendTeamDirectMessageAsync(
                teamId,
                otherTeamId,
                user.GetUserId()!.Value,
                request,
                ct), StatusCodes.Status201Created))
            .RequireAuthorization(Permissions.TeamsParticipate)
            .RequireDistributedRateLimiting("chat-message", permitLimit: 20, windowSeconds: 60)
            .WithName("SendTeamDirectChatMessage")
            .WithSummary("Send a message to a private team-to-team chat");

        v1.MapPost("/teams/{teamId:guid}/chat-with/{otherTeamId:guid}/read", async (
            Guid teamId,
            Guid otherTeamId,
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.MarkTeamDirectReadAsync(
                teamId,
                otherTeamId,
                user.GetUserId()!.Value,
                ct), StatusCodes.Status204NoContent))
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithName("MarkTeamDirectChatRead")
            .WithSummary("Mark a private team-to-team chat as read");

        v1.MapGet("/teams/{teamId:guid}/chat/mute", async (Guid teamId, ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.GetTeamMuteAsync(teamId, user.GetUserId()!.Value, ct)))
            .WithName("GetTeamChatMute");

        v1.MapPut("/teams/{teamId:guid}/chat/mute", async (Guid teamId, ClaimsPrincipal user, SetChatMuteRequest request, ChatService service, CancellationToken ct) =>
            ToResult(await service.SetTeamMuteAsync(teamId, user.GetUserId()!.Value, request.MutedUntilUtc, ct)))
            .WithName("SetTeamChatMute");

        v1.MapDelete("/teams/{teamId:guid}/chat/mute", async (Guid teamId, ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.ClearTeamMuteAsync(teamId, user.GetUserId()!.Value, ct), StatusCodes.Status204NoContent))
            .WithName("ClearTeamChatMute");

        v1.MapDelete("/teams/{teamId:guid}/chat/messages/{messageId:guid}", async (
            Guid teamId,
            Guid messageId,
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.DeleteTeamMessageAsync(teamId, user.GetUserId()!.Value, messageId, ct), StatusCodes.Status204NoContent))
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithName("DeleteTeamChatMessage")
            .WithSummary("Delete a message from a team chat as captain");

        v1.MapPost("/chat/messages/{messageId:guid}/reports", async (
            Guid messageId,
            ClaimsPrincipal user,
            [FromBody] ReportChatMessageRequest request,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.ReportMessageAsync(messageId, user.GetUserId()!.Value, request.Reason, ct), StatusCodes.Status201Created))
            .WithName("ReportChatMessage")
            .WithSummary("Report a retained chat message for moderation");

        v1.MapPut("/chat/messages/{messageId:guid}/reaction", async (
            Guid messageId,
            ClaimsPrincipal user,
            [FromBody] SetChatReactionRequest request,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.SetReactionAsync(messageId, user.GetUserId()!.Value, request.Reaction, ct), StatusCodes.Status200OK))
            .RequireDistributedRateLimiting("chat-message", permitLimit: 40, windowSeconds: 60)
            .WithName("SetChatMessageReaction");

        v1.MapDelete("/chat/messages/{messageId:guid}/reaction", async (
            Guid messageId,
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.ClearReactionAsync(messageId, user.GetUserId()!.Value, ct), StatusCodes.Status200OK))
            .RequireDistributedRateLimiting("chat-message", permitLimit: 40, windowSeconds: 60)
            .WithName("ClearChatMessageReaction");

        v1.MapGet("/chat/messages/{messageId:guid}/readers", async (
            Guid messageId,
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) =>
            ToResult(await service.GetMessageReadersAsync(messageId, user.GetUserId()!.Value, ct)))
            .WithName("GetChatMessageReaders")
            .WithSummary("Get players who have seen a retained chat message");

        v1.MapPost("/chat/global/read", async (ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.MarkGlobalReadAsync(user.GetUserId()!.Value, ct), StatusCodes.Status204NoContent))
            .WithName("MarkGlobalChatRead");

        v1.MapPost("/teams/{teamId:guid}/chat/read", async (Guid teamId, ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.MarkTeamReadAsync(teamId, user.GetUserId()!.Value, ct), StatusCodes.Status204NoContent))
            .WithName("MarkTeamChatRead");

        v1.MapGet("/chat/unread-summary", async (ClaimsPrincipal user, ChatService service, CancellationToken ct) =>
            ToResult(await service.GetUnreadSummaryAsync(user.GetUserId()!.Value, ct)))
            .WithName("GetChatUnreadSummary");

        var admin = v1.MapGroup("/admin/chat")
            .RequireAuthorization(Permissions.AdminChatModerate)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .WithTags("Admin Chat");

        admin.MapGet("/messages", async (
            [FromQuery] Guid? roomId,
            [FromQuery] Guid? teamId,
            [FromQuery] bool? isGlobal,
            [FromQuery] Guid? senderUserId,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            HttpContext http,
            ChatService service,
            CancellationToken ct) =>
        {
            AdminResults.NoStore(http);
            return AdminResults.From(await service.ListAdminMessagesAsync(roomId, teamId, isGlobal, senderUserId, page ?? 1, pageSize ?? 50, ct));
        })
        .RequireDistributedRateLimiting("admin-chat-read", permitLimit: 60, windowSeconds: 60)
        .WithName("AdminListChatMessages")
        .WithSummary("Browse retained messages across global and team chats");

        admin.MapPost("/messages/{messageId:guid}/delete", async (
            Guid messageId,
            ClaimsPrincipal user,
            [FromBody] AdminChatDeleteRequest request,
            ChatService service,
            CancellationToken ct) =>
            AdminResults.From(await service.DeleteMessageAsAdminAsync(messageId, user.GetUserId()!.Value, request.Reason, ct)))
            .WithName("AdminDeleteChatMessage")
            .WithSummary("Delete a retained chat message and audit the action");

        admin.MapPost("/bans", async (
            ClaimsPrincipal user,
            [FromBody] AdminChatBanRequest request,
            ChatService service,
            CancellationToken ct) =>
            AdminResults.From(await service.BanUserAsync(request, user.GetUserId()!.Value, ct)))
            .WithName("AdminBanChatUser")
            .WithSummary("Ban a user from one room or all chat rooms");

        admin.MapDelete("/bans/{banId:guid}", async (
            Guid banId,
            ClaimsPrincipal user,
            ChatService service,
            CancellationToken ct) =>
            AdminResults.From(await service.UnbanUserAsync(banId, user.GetUserId()!.Value, ct)))
            .WithName("AdminUnbanChatUser")
            .WithSummary("Lift a chat ban");

        admin.MapGet("/bans", async (
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            HttpContext http,
            ChatService service,
            CancellationToken ct) =>
        {
            AdminResults.NoStore(http);
            return AdminResults.From(await service.ListAdminBansAsync(page ?? 1, pageSize ?? 50, ct));
        })
        .WithName("AdminListChatBans")
        .WithSummary("Browse active chat bans");

        admin.MapGet("/reports", async (
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            HttpContext http,
            ChatService service,
            CancellationToken ct) =>
        {
            AdminResults.NoStore(http);
            return AdminResults.From(await service.ListAdminReportsAsync(page ?? 1, pageSize ?? 50, ct));
        })
        .WithName("AdminListChatReports")
        .WithSummary("Browse chat reports and the reported retained message");

        admin.MapPost("/reports/{reportId:guid}/review", async (
            Guid reportId,
            ClaimsPrincipal user,
            [FromBody] ReviewChatReportRequest request,
            ChatService service,
            CancellationToken ct) =>
            AdminResults.From(await service.ReviewReportAsync(reportId, request.Status, user.GetUserId()!.Value, ct)))
            .WithName("AdminReviewChatReport")
            .WithSummary("Dismiss or action a chat report");
    }

    private static IResult ToResult(Result<ChatMessagePageDto> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    private static IResult ToResult(Result<ChatDirectRoomDto> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    private static IResult ToResult(Result<ChatMessageDto> result, int successStatus) =>
        result.IsSuccess
            ? Results.Json(result.Value, statusCode: successStatus)
            : Problem(result.Error);

    private static IResult ToResult(Result<ChatMuteDto> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    private static IResult ToResult(Result<ChatMessageReactionsDto> result, int successStatus) =>
        result.IsSuccess ? Results.Json(result.Value, statusCode: successStatus) : Problem(result.Error);

    private static IResult ToResult(Result<ChatUnreadSummaryDto> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    private static IResult ToResult(Result<ChatMessageReadersDto> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    private static IResult ToResult(Result result, int successStatus)
    {
        if (!result.IsSuccess)
        {
            return Problem(result.Error);
        }

        return successStatus == StatusCodes.Status204NoContent
            ? Results.NoContent()
            : Results.Ok();
    }

    private static IResult Problem(Error error)
    {
        var status = error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Problem(title: error.Code, detail: error.Description, statusCode: status);
    }
}
