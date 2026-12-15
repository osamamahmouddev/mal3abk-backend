using Malabak.Api.Infrastructure.Audit;
using System.Security.Claims;
using Asp.Versioning.Builder;
using FluentValidation;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Application.ExternalVenues;
using Malabak.Modules.Matches.Application.Matches.BookingWatch;
using Malabak.Modules.Matches.Application.Matches.Attendance;
using Malabak.Modules.Matches.Application.Matches.CancelMatch;
using Malabak.Modules.Matches.Application.Matches.GetDisputedMatches;
using Malabak.Modules.Matches.Application.Matches.GetMatchById;
using Malabak.Modules.Matches.Application.Matches.GetMatchHistory;
using Malabak.Modules.Matches.Application.Matches.GetUpcomingMatches;
using Malabak.Modules.Matches.Application.Matches.LinkBooking;
using Malabak.Modules.Matches.Application.Matches.ScheduleMatch;
using Malabak.Modules.Matches.Application.Matches.SubmitResult;
using Malabak.Modules.Matches.Application.Matches.VenueBooking;
using Malabak.Modules.Matches.Application.Matches.VerifyResult;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public static class MatchEndpoints
{
    public static void MapMatchEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var matches = app.MapGroup("/api/v{version:apiVersion}/matches")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithTags("Matches");

        // Staff moderation of disputed results and rankings (TASK-705), under /admin for the admin token audience.
        var moderation = app.MapGroup("/api/v{version:apiVersion}/admin/moderation")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.AdminDisputesResolve)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .WithTags("Admin Moderation");

        // 1. Get upcoming matches
        matches.MapGet("/upcoming", async (
            [FromQuery] Guid? teamId,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            ClaimsPrincipal user,
            IQueryHandler<GetUpcomingMatchesQuery, Result<PagedList<MatchDto>>> handler,
            CancellationToken ct) =>
        {
            var query = new GetUpcomingMatchesQuery(teamId, page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize, user.GetUserId());
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .WithName("GetUpcomingMatches")
        .WithSummary("Get upcoming matches and those finished within the last 7 days that still await a verified result, optionally filtered by team");

        // 2. Get match history
        matches.MapGet("/history", async (
            [FromQuery] Guid? teamId,
            [FromQuery] MatchStatus? status,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            ClaimsPrincipal user,
            IQueryHandler<GetMatchHistoryQuery, Result<PagedList<MatchDto>>> handler,
            CancellationToken ct) =>
        {
            var query = new GetMatchHistoryQuery(teamId, status, page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize, user.GetUserId());
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .WithName("GetMatchHistory")
        .WithSummary("Get completed, disputed, or cancelled match history");

        // 3. Get match by ID
        matches.MapGet("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetMatchByIdQuery, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetMatchByIdQuery(id, user.GetUserId()), ct);
            return ToResult(result);
        })
        .WithName("GetMatchById")
        .WithSummary("Get details of a specific match by ID");

        matches.MapGet("/{id:guid}/attendance", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetMatchAttendanceQuery, Result<MatchAttendanceSummaryDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetMatchAttendanceQuery(id, user.GetUserId()!.Value), ct);
            return ToResult(result);
        })
        .WithName("GetMatchAttendance")
        .WithSummary("Get the attendance choices for active players from either team");

        matches.MapPut("/{id:guid}/attendance", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] UpdateMatchAttendanceRequest request,
            ICommandHandler<UpdateMatchAttendanceCommand, Result<MatchAttendanceSummaryDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new UpdateMatchAttendanceCommand(id, user.GetUserId()!.Value, request.Status), ct);
            return ToResult(result);
        })
        .WithName("UpdateMatchAttendance")
        .WithSummary("Set the current player's attendance before kick-off");

        // 4. Schedule match directly
        matches.MapPost("/schedule", async (
            [FromQuery] Guid homeTeamId,
            ClaimsPrincipal user,
            [FromBody] ScheduleMatchRequest request,
            ICommandHandler<ScheduleMatchCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new ScheduleMatchCommand(
                homeTeamId,
                request.AwayTeamId,
                request.ScheduledStartUtc,
                request.DurationMinutes,
                request.PitchId,
                request.VenueId,
                request.VenueName,
                request.BookingId,
                request.Notes,
                callerId,
                request.ExternalVenue);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status201Created, result.IsSuccess ? $"/api/v1/matches/{result.Value.Id}" : null);
        })
        .WithName("ScheduleMatch")
        .WithSummary("Directly schedule a match against another team (Captain only)");

        // 5. Cancel scheduled match
        matches.MapPost("/{id:guid}/cancel", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            [FromBody] CancelMatchRequest request,
            ICommandHandler<CancelMatchCommand, Result> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new CancelMatchCommand(
                id,
                teamId,
                request.Reason,
                callerId);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("CancelMatch")
        .WithSummary("Cancel a scheduled match before kick-off (Captain only)");

        // 6. Link match to pitch booking
        matches.MapPost("/{id:guid}/link-booking", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            [FromBody] LinkMatchBookingRequest request,
            ICommandHandler<LinkMatchBookingCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new LinkMatchBookingCommand(
                id,
                teamId,
                request.BookingId,
                callerId);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("LinkMatchBooking")
        .WithSummary("Link an existing pitch booking to a scheduled match (Captain only)");

        // 5b. The hour was taken at the venue: propose another one to the other team (this match is called off for nobody)
        matches.MapPost("/{id:guid}/new-time", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            [FromBody] ProposeNewMatchTimeRequest request,
            MatchCommitments commitments,
            CancellationToken ct) =>
        {
            var result = await commitments.ProposeNewTimeAsync(id, teamId, user.GetUserId()!.Value, request, ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/matches/challenges/{result.Value.Id}", result.Value)
                : Results.Problem(title: result.Error.Code, detail: result.Error.Description, statusCode: result.Error.Type switch
                {
                    ErrorType.NotFound => StatusCodes.Status404NotFound,
                    ErrorType.Forbidden => StatusCodes.Status403Forbidden,
                    _ => StatusCodes.Status400BadRequest
                });
        })
        .Produces<TeamChallengeDto>(StatusCodes.Status201Created)
        .WithName("ProposeNewMatchTime")
        .WithSummary("After the match's hour was booked by someone else, propose another hour at the same venue (Captain only)");

        // 5c. How reliable a team is about matches it agreed to
        matches.MapGet("/teams/{teamId:guid}/reliability", async (Guid teamId, MatchCommitments commitments, CancellationToken ct) =>
            Results.Ok(await commitments.GetReliabilityAsync(teamId, ct)))
        .Produces<TeamReliabilityDto>()
        .WithName("GetTeamReliability")
        .WithSummary("Matches played, withdrawals, late withdrawals and matches called off unbooked over the last 90 days");

        // 6a. Pitches outside Malabak other teams played at, near the player or by name (the point is never stored)
        matches.MapGet("/external-venues/suggestions", async (
            [FromQuery] string? q,
            [FromQuery] double? lat,
            [FromQuery] double? lng,
            [FromQuery] int? limit,
            ExternalVenueDirectory directory,
            CancellationToken ct) => Results.Ok(await directory.SuggestAsync(q, lat, lng, limit, ct)))
        .Produces<IReadOnlyList<ExternalVenueSuggestion>>()
        .WithName("SuggestExternalVenues")
        .WithSummary("Suggest pitches outside Malabak that other teams agreed to play at, nearest or most played first");

        // 6b. A member of either team marks the pitch outside Malabak as booked (or as no longer booked)
        matches.MapPost("/{id:guid}/venue-booking/confirm", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            ICommandHandler<UpdateVenueBookingCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new UpdateVenueBookingCommand(id, teamId, user.GetUserId()!.Value, Booked: true), ct);
            return ToResult(result);
        })
        .WithName("ConfirmMatchVenueBooking")
        .WithSummary("Mark the external venue as booked after calling it (any member of either team)");

        matches.MapPost("/{id:guid}/venue-booking/reopen", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            ICommandHandler<UpdateVenueBookingCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new UpdateVenueBookingCommand(id, teamId, user.GetUserId()!.Value, Booked: false), ct);
            return ToResult(result);
        })
        .WithName("ReopenMatchVenueBooking")
        .WithSummary("Say the external venue's booking fell through so the teams rebook (any member of either team)");

        // 7. Submit match score
        matches.MapPost("/{id:guid}/results", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            [FromBody] SubmitMatchResultRequest request,
            ICommandHandler<SubmitMatchResultCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new SubmitMatchResultCommand(
                id,
                teamId,
                request.HomeScore,
                request.AwayScore,
                callerId);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("SubmitMatchResult")
        .WithSummary("Submit match scores (Captain of either team)");

        // 8. Verify or dispute match score
        matches.MapPost("/{id:guid}/results/verify", async (
            Guid id,
            [FromQuery] Guid teamId,
            ClaimsPrincipal user,
            [FromBody] VerifyMatchResultRequest request,
            ICommandHandler<VerifyMatchResultCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new VerifyMatchResultCommand(
                id,
                teamId,
                request.Action,
                request.DisputeReason,
                callerId);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("VerifyMatchResult")
        .WithSummary("Confirm or dispute submitted match results (Opposing Captain only)");

        // 9. Admin dispute moderation queue
        moderation.MapGet("/matches/disputes", async (
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IQueryHandler<GetDisputedMatchesQuery, Result<PagedList<DisputedMatchDto>>> handler,
            CancellationToken ct) =>
        {
            var query = new GetDisputedMatchesQuery(page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize);
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .RequireAuthorization(Permissions.AdminDisputesResolve)
        .Produces<Malabak.Modules.Matches.Application.Common.PagedList<Malabak.Modules.Matches.Application.Common.DisputedMatchDto>>()
        .WithName("GetDisputedMatchesQueue")
        .WithSummary("Get disputed matches queue for moderation (Admin only)");

        // 10. Admin trigger ranking recalculation
        moderation.MapPost("/rankings/recalculate", async (
            Malabak.Modules.Matches.Infrastructure.Jobs.RankingRecalculationJob job,
            CancellationToken ct) =>
        {
            var matchCount = await job.ExecuteRecalculationAsync(ct);
            return Results.Ok(new { MatchesReplayed = matchCount, Message = "Rankings recalculation completed successfully." });
        })
        .RequireAuthorization(Permissions.AdminDisputesResolve)
        .Audited("admin.rankings.recalculated", "Ranking", "version")
        .WithName("RecalculateTeamRankings")
        .WithSummary("Trigger on-demand team ranking recalculation across all confirmed matches (Admin only)");

        // 11. Admin resolve dispute
        moderation.MapPost("/matches/{id:guid}/disputes/resolve", async (
            Guid id,
            [FromBody] ResolveMatchDisputeRequest request,
            ClaimsPrincipal user,
            IValidator<Malabak.Modules.Matches.Application.Matches.ResolveDispute.ResolveMatchDisputeCommand> validator,
            ICommandHandler<Malabak.Modules.Matches.Application.Matches.ResolveDispute.ResolveMatchDisputeCommand, Result<MatchDto>> handler,
            CancellationToken ct) =>
        {
            var adminUserId = user.GetUserId()!.Value;
            var command = new Malabak.Modules.Matches.Application.Matches.ResolveDispute.ResolveMatchDisputeCommand(
                id,
                adminUserId,
                request.Action,
                request.ResolutionNotes,
                request.OfficialHomeScore,
                request.OfficialAwayScore);

            var validation = await validator.ValidateAsync(command, ct);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.ToDictionary());
            }

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .RequireAuthorization(Permissions.AdminDisputesResolve)
        .Audited("admin.match_dispute.resolved", "Match")
        .Produces<MatchDto>()
        .WithName("ResolveMatchDispute")
        .WithSummary("Resolve a disputed match result with official score or cancellation (Admin only)");

        // 12. Get match result change audit history
        matches.MapGet("/{id:guid}/audit", async (
            Guid id,
            IQueryHandler<Malabak.Modules.Matches.Application.Matches.GetMatchAuditHistory.GetMatchAuditHistoryQuery, Result<IReadOnlyList<MatchResultAuditDto>>> handler,
            CancellationToken ct) =>
        {
            var query = new Malabak.Modules.Matches.Application.Matches.GetMatchAuditHistory.GetMatchAuditHistoryQuery(id);
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .RequireAuthorization()
        .WithName("GetMatchAuditHistory")
        .WithSummary("Get match result submission and verification audit history");
    }

    private static IResult ToResult(Result result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok();
        }

        return MapError(result.Error);
    }

    private static IResult ToResult<T>(Result<T> result, int successStatusCode = StatusCodes.Status200OK, string? location = null)
    {
        if (result.IsSuccess)
        {
            return successStatusCode switch
            {
                StatusCodes.Status201Created => Results.Created(location ?? string.Empty, result.Value),
                _ => Results.Ok(result.Value)
            };
        }

        return MapError(result.Error);
    }

    private static IResult MapError(Error error)
    {
        var statusCode = error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status500InternalServerError
        };

        return Results.Problem(
            title: error.Description,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
