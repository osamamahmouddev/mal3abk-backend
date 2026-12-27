using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Audit;
using Malabak.Modules.Matches.Application.InternalGames;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public static class InternalGameEndpoints
{
    public static void MapInternalGameEndpoints(this IEndpointRouteBuilder app, ApiVersionSet versions)
    {
        var player = app.MapGroup("/api/v{version:apiVersion}").WithApiVersionSet(versions).MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.TeamsParticipate).WithTags("Internal Games");
        var admin = app.MapGroup("/api/v{version:apiVersion}/admin/moderation").WithApiVersionSet(versions).MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.AdminDisputesResolve).AddEndpointFilter<AdminIpAllowlistFilter>().WithTags("Admin Internal Games");
        player.MapPost("/teams/{teamId:guid}/internal-games", async (Guid teamId, InternalGameInput request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.CreateAsync(teamId, user.GetUserId()!.Value, request, ct)))
            .Produces<InternalGameDto>().WithName("CreateInternalGame");
        player.MapGet("/teams/{teamId:guid}/internal-games", async (Guid teamId, [FromQuery] int? page, [FromQuery] int? pageSize,
            ClaimsPrincipal user, HttpContext http, InternalGameService service, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return From(await service.ListAsync(teamId, user.GetUserId()!.Value, page ?? 1, pageSize ?? 20, false, ct));
        }).Produces<InternalGamePage>().WithName("ListInternalGames");
        player.MapGet("/internal-games/{id:guid}", async (Guid id, ClaimsPrincipal user, HttpContext http, InternalGameService service, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return From(await service.GetAsync(id, user.GetUserId()!.Value, false, ct));
        }).Produces<InternalGameDto>().WithName("GetInternalGame");
        player.MapPost("/internal-games/{id:guid}/cancel", async (Guid id, InternalGameActionRequest request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.CancelAsync(id, user.GetUserId()!.Value, request, false, ct)))
            .Produces<InternalGameDto>().WithName("CancelInternalGame");
        admin.MapGet("/teams/{teamId:guid}/internal-games", async (Guid teamId, [FromQuery] int? page, [FromQuery] int? pageSize,
            ClaimsPrincipal user, HttpContext http, InternalGameService service, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return From(await service.ListAsync(teamId, user.GetUserId()!.Value, page ?? 1, pageSize ?? 20, true, ct));
        }).Produces<InternalGamePage>().WithName("AdminListInternalGames");
        admin.MapGet("/internal-games/{id:guid}", async (Guid id, ClaimsPrincipal user, HttpContext http, InternalGameService service, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return From(await service.GetAsync(id, user.GetUserId()!.Value, true, ct));
        }).Produces<InternalGameDto>().WithName("AdminGetInternalGame");
        admin.MapPost("/internal-games/{id:guid}/cancel", async (Guid id, InternalGameActionRequest request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.CancelAsync(id, user.GetUserId()!.Value, request, true, ct)))
            .Produces<InternalGameDto>().WithName("AdminCancelInternalGame").Audited("admin.internal_game.cancelled", "InternalGame");
        player.MapPatch("/internal-games/{id:guid}", async (Guid id, InternalGameUpdate request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.UpdateAsync(id, user.GetUserId()!.Value, request, ct))).Produces<InternalGameDto>().WithName("UpdateInternalGame");
        player.MapPut("/internal-games/{id:guid}/attendance/me", async (Guid id, InternalGameAttendanceRequest request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.RespondAsync(id, user.GetUserId()!.Value, request, ct))).Produces<InternalGameDto>().WithName("RespondToInternalGame");
        player.MapPut("/internal-games/{id:guid}/squads", async (Guid id, InternalGameSquadsRequest request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.SetSquadsAsync(id, user.GetUserId()!.Value, request, ct))).Produces<InternalGameDto>().WithName("SetInternalGameSquads");
        player.MapPost("/internal-games/{id:guid}/finalize", async (Guid id, InternalGameActionRequest request,
            ClaimsPrincipal user, InternalGameService service, CancellationToken ct) =>
            From(await service.FinalizeAsync(id, user.GetUserId()!.Value, request.Version, ct))).Produces<InternalGameDto>().WithName("FinalizeInternalGame");
    }

    private static IResult From<T>(Result<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);
        var status = result.Error.Type switch
        {
            ErrorType.NotFound => 404,
            ErrorType.Forbidden => 403,
            ErrorType.Unauthorized => 401,
            ErrorType.Conflict => 409,
            ErrorType.Validation => 400,
            _ => 500
        };
        return Results.Problem(title: result.Error.Description, statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
    }
}
