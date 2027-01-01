using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Modules.Teams.Application.SquadPromo;
using Malabak.SharedKernel.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Malabak.Api.Endpoints;

public static class SquadPromoEndpoints
{
    // The same store pages the landing site links to (web/apps/landing/src/lib/links.ts).
    private const string _stores = """
        <div class="stores"><a href="https://play.google.com/store/apps/details?id=com.malabak.app">Google Play</a><a href="https://apps.apple.com/app/id6835570535">App Store</a></div>
        """;

    private const string _productionScheme = "malabak";

    private const string _style = "body{margin:0;min-height:100vh;display:grid;place-items:center;background:#F3F5F9;font-family:system-ui,-apple-system,Segoe UI,Tahoma,sans-serif;color:#0F1B3D}" +
        "main{width:min(88vw,400px);padding:28px 24px;border-radius:24px;background:#fff;text-align:center;box-shadow:0 12px 32px rgba(15,27,61,.12)}" +
        "h1{font-size:24px;margin:0 0 10px}p{color:#5B6478;line-height:1.7;margin:0 0 22px}" +
        "ol{margin:0 0 22px;padding-inline-start:22px;color:#5B6478;line-height:1.9;text-align:start}" +
        "a{display:block;padding:14px;border-radius:14px;background:#D63B2F;color:#fff;text-decoration:none;font-weight:700}" +
        ".stores{display:flex;gap:10px;margin-bottom:12px}.stores a{flex:1;background:#0F1B3D}small{display:block;margin-top:16px;color:#68748B}";

    private static readonly string _styleHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(_style)));

    public static void MapSquadPromoEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var group = app.MapGroup("/api/v{version:apiVersion}/teams/{teamId:guid}/squad-promo")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Malabak.SharedKernel.Authorization.Permissions.TeamsParticipate)
            .WithTags("Squad Promo");

        group.MapGet("/status", async (
            Guid teamId,
            ClaimsPrincipal user,
            ISquadPromoRewardService rewards,
            CancellationToken cancellationToken) =>
        {
            var playerId = user.GetUserId();
            if (playerId is null) return Results.Unauthorized();

            var result = await rewards.GetStatusAsync(teamId, playerId.Value, cancellationToken);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Malabak.Api.Infrastructure.Errors.ProblemResults.For(result.Error, StatusCodes.Status403Forbidden);
        })
        .WithName("GetSquadPromoStatus")
        .WithSummary("Get squad promo progress and reward status for an active team member");

        group.MapPost("/invite", async (
            Guid teamId,
            ClaimsPrincipal user,
            ISquadPromoCampaignService campaigns,
            CancellationToken cancellationToken) =>
        {
            var playerId = user.GetUserId();
            if (playerId is null) return Results.Unauthorized();

            var result = await campaigns.CreateInviteAsync(teamId, playerId.Value, cancellationToken);
            if (result.IsFailure)
            {
                var status = result.Error.Code switch
                {
                    "Teams.SquadPromoDisabled" => StatusCodes.Status404NotFound,
                    "Teams.SquadPromoNotActiveMember" => StatusCodes.Status403Forbidden,
                    _ => StatusCodes.Status400BadRequest
                };
                return Malabak.Api.Infrastructure.Errors.ProblemResults.For(result.Error, status);
            }

            return Results.Ok(new SquadPromoInviteResponse(result.Value.InviteId, result.Value.Code));
        })
        .RequireRateLimiting(TeamEndpoints.InviteRateLimitPolicy)
        .WithName("CreateSquadPromoInvite")
        .WithSummary("Create an external squad promo link for an active team member");

        group.MapDelete("/invite/{inviteId:guid}", async (
            Guid teamId,
            Guid inviteId,
            ClaimsPrincipal user,
            ISquadPromoCampaignService campaigns,
            CancellationToken cancellationToken) =>
        {
            var playerId = user.GetUserId();
            if (playerId is null) return Results.Unauthorized();
            var result = await campaigns.RevokeInviteAsync(teamId, inviteId, playerId.Value, cancellationToken);
            return result.IsSuccess
                ? Results.NoContent()
                : Malabak.Api.Infrastructure.Errors.ProblemResults.For(result.Error, StatusCodes.Status404NotFound);
        })
        .WithName("RevokeSquadPromoInvite")
        .WithSummary("Revoke a squad promo link created by the current team member");

        app.MapGet("/squad-promo/{code}", async (
            string code,
            HttpContext http,
            ISquadPromoCampaignService campaigns,
            CancellationToken cancellationToken) =>
        {
            var result = await campaigns.ValidateInviteAsync(code, cancellationToken);
            if (result.IsFailure) return Results.NotFound();

            http.Response.Headers.ContentSecurityPolicy =
                $"default-src 'none'; style-src 'sha256-{_styleHash}'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            return Results.Content(Page(code, SchemeForHost(http.Request.Host.Host)), "text/html; charset=utf-8");
        })
        .AllowAnonymous()
        .WithName("OpenSquadPromoInvite")
        .ExcludeFromDescription();
    }

    public static string Page(string code, string scheme = _productionScheme)
    {
        var safeCode = System.Net.WebUtility.HtmlEncode(code);
        var safeScheme = System.Net.WebUtility.HtmlEncode(scheme);
        // The stores only have the production app, which does not open staging links.
        var stores = scheme == _productionScheme ? _stores : string.Empty;
        return $$"""
            <!doctype html>
            <html lang="ar" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="robots" content="noindex, nofollow"><title>ملعبك | كود خصم الفريق</title><style>{{_style}}</style></head>
            <body><main><h1>كمّل الفريق وخدوا خصم ١٥٪</h1><ol><li>نزّل تطبيق ملعبك.</li><li>قبل ما تسجّل، ارجع لنفس اللينك ودوس "افتح في تطبيق ملعبك".</li><li>سجّل برقمك وانضم للفريق.</li></ol>{{stores}}<a href="{{safeScheme}}://app/squad-promo/{{safeCode}}">افتح في تطبيق ملعبك</a><small>الخصم لفريق فيه ٥ لاعبين على الأقل، منهم ٤ حسابات جديدة من اللينك، وبيتستخدم مرة واحدة.</small></main></body>
            </html>
            """;
    }

    private static string SchemeForHost(string host) => host.StartsWith("mal3abk-staging.", StringComparison.OrdinalIgnoreCase)
        ? "malabak-staging"
        : _productionScheme;

    public sealed record SquadPromoInviteResponse(Guid InviteId, string Code);
}
