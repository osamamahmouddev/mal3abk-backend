using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Modules.Matches.Application.Challenges.GetAllChallenges;
using Malabak.Modules.Matches.Application.Challenges.GetChallengeById;
using Malabak.Modules.Matches.Application.Challenges.GetTeamChallenges;
using Malabak.Modules.Matches.Application.Challenges.GetTeamAvailability;
using Malabak.Modules.Matches.Application.Challenges.GetChallengeHistory;
using Malabak.Modules.Matches.Application.Challenges.LinkBooking;
using Malabak.Modules.Matches.Application.Challenges.CancelChallenge;
using Malabak.Modules.Matches.Application.Challenges.RespondToChallenge;
using Malabak.Modules.Matches.Application.Challenges.SendChallenge;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Malabak.Api.Endpoints;

public static class ChallengeEndpoints
{
    public static void MapChallengeEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var matches = app.MapGroup("/api/v{version:apiVersion}/matches/challenges")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithTags("Matches", "Challenges");

        // 1. List challenges between all teams. The response is a safe,
        // paginated summary and does not expose private captain/booking data.
        matches.MapGet("/", async (
            [FromQuery] ChallengeStatus? status,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IQueryHandler<GetAllChallengesQuery, Result<PagedList<GlobalChallengeDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new GetAllChallengesQuery(status, page ?? 1, pageSize ?? 20),
                ct);
            return ToResult(result);
        })
        .WithName("GetAllChallenges")
        .WithSummary("List paginated challenge summaries between all teams");

        // 2. Send challenge to another team
        matches.MapPost("/", async (
            ClaimsPrincipal user,
            [FromBody] SendChallengeRequest request,
            ICommandHandler<SendChallengeCommand, Result<TeamChallengeDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new SendChallengeCommand(
                request.ChallengerTeamId,
                request.ChallengedTeamId,
                callerId,
                request.ProposedDateUtc,
                request.DurationMinutes,
                request.ProposedPitchId,
                request.ProposedVenueId,
                request.ProposedVenueName,
                request.Notes,
                request.ExternalVenue);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status201Created, result.IsSuccess ? $"/api/v1/matches/challenges/{result.Value.Id}" : null);
        })
        .WithName("SendChallenge")
        .WithSummary("Send a match challenge to another team (Captain or ViceCaptain only)");

        // 3. Respond to challenge (Accept, Decline, CounterPropose)
        matches.MapPost("/{id:guid}/respond", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] RespondToChallengeRequest request,
            ICommandHandler<RespondToChallengeCommand, Result<TeamChallengeDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new RespondToChallengeCommand(
                id,
                request.RespondingTeamId,
                callerId,
                request.Action,
                request.NewProposedDateUtc,
                request.NewDurationMinutes,
                request.NewProposedPitchId,
                request.NewProposedVenueId,
                request.NewProposedVenueName,
                request.Notes,
                request.DeclineReason,
                request.NewExternalVenue);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("RespondToChallenge")
        .WithSummary("Respond to a challenge: Accept, Decline, or CounterPropose (Acceptance does not automatically book a pitch)");

        // 3a. Cancel the latest challenge offer. Only the team that made the latest offer may cancel it.
        matches.MapPost("/{id:guid}/cancel", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] CancelChallengeRequest request,
            ICommandHandler<CancelChallengeCommand, Result<TeamChallengeDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var result = await handler.HandleAsync(new CancelChallengeCommand(id, request.TeamId, callerId), ct);
            return ToResult(result);
        })
        .WithName("CancelChallenge")
        .WithSummary("Cancel an open challenge offer made by the caller's team");

        // 3b. Link pitch booking to accepted challenge
        matches.MapPost("/{id:guid}/link-booking", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] LinkChallengeBookingRequest request,
            ICommandHandler<LinkChallengeBookingCommand, Result<TeamChallengeDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new LinkChallengeBookingCommand(id, request.TeamId, callerId, request.BookingId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("LinkChallengeBooking")
        .WithSummary("Link an accepted challenge to a pitch booking");

        // 4. Get challenge by ID
        matches.MapGet("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetChallengeByIdQuery, Result<TeamChallengeDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var result = await handler.HandleAsync(new GetChallengeByIdQuery(id, callerId), ct);
            return ToResult(result);
        })
        .WithName("GetChallengeById")
        .WithSummary("Get match challenge details");

        matches.MapGet("/{id:guid}/history", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetChallengeHistoryQuery, Result<IReadOnlyList<ChallengeEventDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetChallengeHistoryQuery(id, user.GetUserId()!.Value), ct);
            return ToResult(result);
        })
        .WithName("GetChallengeHistory")
        .WithSummary("Get the chronological challenge events for either participating captain");

        // 5. List team challenges
        var teamChallenges = app.MapGroup("/api/v{version:apiVersion}/teams/{teamId:guid}/challenges")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithTags("Matches", "Challenges");

        teamChallenges.MapGet("/", async (
            Guid teamId,
            ClaimsPrincipal user,
            [FromQuery] ChallengeStatus? status,
            IQueryHandler<GetTeamChallengesQuery, Result<IReadOnlyList<TeamChallengeDto>>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var result = await handler.HandleAsync(new GetTeamChallengesQuery(teamId, callerId, status), ct);
            return ToResult(result);
        })
        .WithName("GetTeamChallenges")
        .WithSummary("List challenges (sent and received) for a team (Captain or ViceCaptain only)");

        app.MapGet("/api/v{version:apiVersion}/teams/{teamId:guid}/availability", async (
            Guid teamId,
            [FromQuery] Guid callerTeamId,
            [FromQuery] DateTime fromUtc,
            [FromQuery] DateTime toUtc,
            [FromQuery] int durationMinutes,
            ClaimsPrincipal user,
            IQueryHandler<GetTeamAvailabilityQuery, Result<TeamAvailabilityDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new GetTeamAvailabilityQuery(teamId, callerTeamId, user.GetUserId()!.Value, fromUtc, toUtc, durationMinutes),
                ct);
            return ToResult(result);
        })
        .WithApiVersionSet(apiVersionSet)
        .MapToApiVersion(1, 0)
        .RequireAuthorization(Permissions.TeamsParticipate)
        .WithTags("Matches", "Challenges")
        .WithName("GetTeamAvailability")
        .WithSummary("Show available challenge start times for a team");
    }

    private static IResult ToResult<T>(Result<T> result, int successStatus = StatusCodes.Status200OK, string? locationUri = null)
    {
        if (result.IsSuccess)
        {
            return successStatus == StatusCodes.Status201Created && !string.IsNullOrEmpty(locationUri)
                ? Results.Created(locationUri, result.Value)
                : Results.Ok(result.Value);
        }

        var status = result.Error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Problem(title: result.Error.Code, detail: result.Error.Description, statusCode: status);
    }
}
