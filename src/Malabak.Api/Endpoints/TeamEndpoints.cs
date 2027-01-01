using Malabak.Api.Infrastructure.Audit;
using System.Security.Claims;
using Asp.Versioning.Builder;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Api.Infrastructure.Media;
using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.Teams.CreateTeam;
using Malabak.Modules.Teams.Application.Teams.Invitations.AcceptTeamInvitation;
using Malabak.Modules.Teams.Application.Teams.Invitations.CreateTeamInvitation;
using Malabak.Modules.Teams.Application.Teams.Invitations.PreviewTeamInvitation;
using Malabak.Modules.Teams.Application.Teams.Invitations.GetPendingTeamInvitations;
using Malabak.Modules.Teams.Application.Teams.Invitations.CancelTeamInvitation;
using Malabak.Modules.Teams.Application.Teams.JoinRequests.ApproveJoinRequest;
using Malabak.Modules.Teams.Application.Teams.JoinRequests.DeclineJoinRequest;
using Malabak.Modules.Teams.Application.Teams.JoinRequests.GetTeamJoinRequests;
using Malabak.Modules.Teams.Application.Teams.JoinRequests.RequestToJoinTeam;
using Malabak.Modules.Teams.Application.Teams.Members.LeaveTeam;
using Malabak.Modules.Teams.Application.Teams.Members.RemoveTeamMember;
using Malabak.Modules.Teams.Application.Teams.Members.TransferCaptaincy;
using Malabak.Modules.Teams.Application.Teams.Members.CaptaincyOffers;
using Malabak.Modules.Teams.Application.Teams.Members.UpdateMemberRole;
using Malabak.Modules.Teams.Application.Teams.Queries.DiscoverTeams;
using Malabak.Modules.Teams.Application.Teams.Queries.CheckTeamNameAvailability;
using Malabak.Modules.Teams.Application.Teams.Queries.GetMyTeams;
using Malabak.Modules.Teams.Application.Teams.Queries.GetTeamById;
using Malabak.Modules.Teams.Application.Teams.Queries.GetTeamProfile;
using Malabak.Modules.Teams.Application.Teams.Queries.GetTeamStats;
using Malabak.Modules.Teams.Application.Teams.Settings.UpdateTeamSettings;
using Malabak.Modules.Teams.Application.Teams.Settings.UpdateTeamProfile;
using Malabak.Modules.Teams.Application.Teams.Tactics.SaveTeamTactics;
using Malabak.Modules.Teams.Application.Teams.Following.FollowTeam;
using Malabak.Modules.Teams.Application.Teams.Following.UnfollowTeam;
using Malabak.Modules.Teams.Application.Teams.Following.GetMyFollowedTeams;
using Malabak.Modules.Teams.Application.Teams.Following.GetTeamFollowers;
using Malabak.Modules.Teams.Application.Teams.Stories;
using Malabak.Modules.Teams.Application.Teams.Stories.CreateTeamStory;
using Malabak.Modules.Teams.Application.Teams.Stories.GetTeamStories;
using Malabak.Modules.Teams.Application.Teams.Stories.RemoveTeamStory;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

namespace Malabak.Api.Endpoints;

public static class TeamEndpoints
{
    public const string InviteRateLimitPolicy = "team-invite";

    /// <summary>
    /// Per player (else per IP) limit on resolving and accepting invite codes, so codes cannot be guessed by trying them:
    /// a few dozen tries an hour against about a billion possible codes.
    /// </summary>
    public static void AddTeamInviteRateLimit(this RateLimiterOptions options) =>
        options.AddPolicy(InviteRateLimitPolicy, http => RateLimitPartition.GetSlidingWindowLimiter(
            http.User.FindFirst("sub")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromHours(1), SegmentsPerWindow = 6, QueueLimit = 0 }));

    public static void MapTeamEndpoints(this IEndpointRouteBuilder app, ApiVersionSet apiVersionSet)
    {
        var teams = app.MapGroup("/api/v{version:apiVersion}/teams")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithTags("Teams");

        // Staff moderation of fair-play reports (TASK-705). Admin tokens use the admin audience, so these live under /admin
        // rather than in the player-only /teams group (a route cannot require both audiences).
        var moderation = app.MapGroup("/api/v{version:apiVersion}/admin/moderation")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.AdminDisputesResolve)
            .AddEndpointFilter<AdminIpAllowlistFilter>()
            .WithTags("Admin Moderation");

        // 0. Discover public teams
        teams.MapGet("/", async (
            ClaimsPrincipal user,
            [FromQuery] string? search,
            [FromQuery] string? city,
            [FromQuery] string? governorate,
            [FromQuery] string? district,
            [FromQuery] double? minRating,
            [FromQuery] double? maxRating,
            [FromQuery] int? minAge,
            [FromQuery] int? maxAge,
            [FromQuery] bool? isRecruiting,
            [FromQuery] bool? isOpenForChallenges,
            [FromQuery] string? sortBy,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IQueryHandler<DiscoverTeamsQuery, Result<PagedList<TeamDiscoveryDto>>> handler,
            CancellationToken ct) =>
        {
            var requestingPlayerId = user.GetUserId();
            var query = new DiscoverTeamsQuery(
                search,
                city,
                governorate,
                district,
                minRating,
                maxRating,
                minAge,
                maxAge,
                isRecruiting,
                isOpenForChallenges,
                sortBy,
                page ?? 1,
                pageSize ?? 20,
                requestingPlayerId);

            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .WithName("DiscoverTeams")
        .WithSummary("Discover public teams with filters, pagination, and challenge eligibility");

        // 1. Create team (Creator becomes Captain)
        teams.MapGet("/name-availability", async (
            [FromQuery] string name,
            [FromQuery] string city,
            IQueryHandler<CheckTeamNameAvailabilityQuery, Result<TeamNameAvailabilityDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new CheckTeamNameAvailabilityQuery(name, city), ct);
            return ToResult(result);
        })
        .WithName("CheckTeamNameAvailability")
        .WithSummary("Check whether a team name is already used in the selected city");

        // 1b. Create team (Creator becomes Captain)
        teams.MapPost("/", async (
            ClaimsPrincipal user,
            [FromBody] CreateTeamApiRequest request,
            MediaService media,
            ICommandHandler<CreateTeamCommand, Result<TeamDetailDto>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var logoUrl = request.LogoUrl;
            if (request.LogoMediaId is { } logoMediaId)
            {
                if (await media.FindOwnedReadyAsync(logoMediaId, playerId, MediaPurpose.TeamLogo, ct) is null)
                {
                    return Results.Problem(title: "Media.NotFound", detail: "Upload the team logo first.", statusCode: StatusCodes.Status400BadRequest);
                }

                logoUrl = MediaService.PublicUrl(logoMediaId, "medium");
            }

            var command = new CreateTeamCommand(
                playerId,
                request.Name,
                request.Description,
                request.City,
                request.Governorate,
                request.District,
                logoUrl,
                request.CoverUrl,
                request.MinPreferredAge,
                request.MaxPreferredAge,
                request.IsPublic,
                request.IsRecruiting,
                request.IsOpenForChallenges,
                request.TeamColor);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status201Created, result.IsSuccess ? $"/api/v1/teams/{result.Value.Id}" : null);
        })
        .WithName("CreateTeam")
        .WithSummary("Create a new football team (authenticated player becomes Captain)");

        // 2. Generate or rotate shareable 6-character invite code
        teams.MapPost("/{id:guid}/invitations", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] CreateInvitationApiRequest? request,
            ICommandHandler<CreateTeamInvitationCommand, Result<TeamInvitationDto>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var command = new CreateTeamInvitationCommand(id, playerId, request?.ValidityDays ?? 7, request?.InvitedPlayerId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("CreateTeamInvitation")
        .WithSummary("Generate or rotate a unique 6-character team invite code (Captain or ViceCaptain only)");

        // 3. Accept invitation via 6-character code
        teams.MapPost("/invitations/accept", async (
            ClaimsPrincipal user,
            [FromBody] AcceptTeamInvitationApiRequest request,
            ICommandHandler<AcceptTeamInvitationCommand, Result<TeamDetailDto>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var command = new AcceptTeamInvitationCommand(request.InviteCode, playerId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("AcceptTeamInvitation")
        .WithSummary("Join a team using a unique 6-character invite code")
        .RequireRateLimiting(InviteRateLimitPolicy);

        // 3b. See which team an invite code (typed or from a shared link) leads to, before choosing to join
        teams.MapGet("/invitations/{code}", async (
            string code,
            ClaimsPrincipal user,
            IQueryHandler<PreviewTeamInvitationQuery, Result<TeamInvitePreviewDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new PreviewTeamInvitationQuery(code, user.GetUserId()!.Value), ct);
            return ToResult(result);
        })
        .WithName("PreviewTeamInvitation")
        .WithSummary("Public facts of the team behind a valid invite code; never joins")
        .RequireRateLimiting(InviteRateLimitPolicy);

        teams.MapGet("/{id:guid}/invitations/pending", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetPendingTeamInvitationsQuery, Result<IReadOnlyList<PendingTeamInvitationDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetPendingTeamInvitationsQuery(id, user.GetUserId()!.Value), ct);
            return ToResult(result);
        })
        .WithName("GetPendingTeamInvitations")
        .WithSummary("List targeted invitations still waiting for players");

        teams.MapDelete("/{id:guid}/invitations/{invitationId:guid}", async (
            Guid id,
            Guid invitationId,
            ClaimsPrincipal user,
            ICommandHandler<CancelTeamInvitationCommand, Result> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new CancelTeamInvitationCommand(id, invitationId, user.GetUserId()!.Value), ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("CancelTeamInvitation")
        .WithSummary("Cancel a pending targeted team invitation");

        // 4. Remove member or leave team
        teams.MapDelete("/{id:guid}/members/{memberPlayerId:guid}", async (
            Guid id,
            Guid memberPlayerId,
            ClaimsPrincipal user,
            ICommandHandler<RemoveTeamMemberCommand, Result> handler,
            CancellationToken ct) =>
        {
            var requestingPlayerId = user.GetUserId()!.Value;
            var command = new RemoveTeamMemberCommand(id, memberPlayerId, requestingPlayerId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("RemoveTeamMember")
        .WithSummary("Remove a member from team roster (Captain) or leave team (Self)");

        // 5. Transfer captaincy
        teams.MapPost("/{id:guid}/transfer-captaincy", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] TransferCaptaincyApiRequest request,
            ICommandHandler<TransferCaptaincyCommand, Result> handler,
            CancellationToken ct) =>
        {
            var currentCaptainId = user.GetUserId()!.Value;
            var command = new TransferCaptaincyCommand(id, request.NewCaptainPlayerId, currentCaptainId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("TransferTeamCaptaincy")
        .WithSummary("Legacy immediate captaincy transfer; pending-offer endpoints should be used by player clients");

        // 5a. Captaincy offer flow: the recipient must explicitly accept.
        teams.MapPost("/{id:guid}/captaincy/offers", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] CreateCaptaincyOfferApiRequest request,
            ICommandHandler<CreateCaptaincyOfferCommand, Result<CaptaincyOfferDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new CreateCaptaincyOfferCommand(id, request.ToPlayerId, user.GetUserId()!.Value), ct);
            return ToResult(result, StatusCodes.Status201Created);
        })
        .WithName("CreateCaptaincyOffer")
        .WithSummary("Offer captaincy to an active member; the member must accept");

        teams.MapGet("/{id:guid}/captaincy/offers/pending", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetPendingCaptaincyOfferQuery, Result<CaptaincyOfferDto?>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetPendingCaptaincyOfferQuery(id, user.GetUserId()!.Value), ct);
            return ToResult(result);
        })
        .WithName("GetPendingCaptaincyOffer")
        .WithSummary("Get the pending captaincy offer visible to the current team member");

        teams.MapPost("/{id:guid}/captaincy/offers/{offerId:guid}/respond", async (
            Guid id,
            Guid offerId,
            ClaimsPrincipal user,
            [FromBody] RespondCaptaincyOfferApiRequest request,
            ICommandHandler<RespondCaptaincyOfferCommand, Result<CaptaincyOfferDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new RespondCaptaincyOfferCommand(id, offerId, user.GetUserId()!.Value, request.Accept), ct);
            return ToResult(result);
        })
        .WithName("RespondToCaptaincyOffer")
        .WithSummary("Accept or decline a captaincy offer as its recipient");

        teams.MapDelete("/{id:guid}/captaincy/offers/{offerId:guid}", async (
            Guid id,
            Guid offerId,
            ClaimsPrincipal user,
            ICommandHandler<CancelCaptaincyOfferCommand, Result> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new CancelCaptaincyOfferCommand(id, offerId, user.GetUserId()!.Value), ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("CancelCaptaincyOffer")
        .WithSummary("Cancel a pending captaincy offer as the current captain");

        // 5b. Appoint a vice-captain or set one back to member
        teams.MapPut("/{id:guid}/members/{memberPlayerId:guid}/role", async (
            Guid id,
            Guid memberPlayerId,
            ClaimsPrincipal user,
            [FromBody] UpdateMemberRoleApiRequest request,
            ICommandHandler<UpdateMemberRoleCommand, Result> handler,
            CancellationToken ct) =>
        {
            var captainId = user.GetUserId()!.Value;
            var command = new UpdateMemberRoleCommand(id, memberPlayerId, (TeamRole)request.Role, captainId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("UpdateTeamMemberRole")
        .WithSummary("Set an active member's role to ViceCaptain (2) or Member (3) (Captain only)");

        // 6. Get team by ID
        teams.MapGet("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetTeamByIdQuery, Result<TeamDetailDto>> handler,
            CancellationToken ct) =>
        {
            var requestingPlayerId = user.GetUserId();
            var result = await handler.HandleAsync(new GetTeamByIdQuery(id, requestingPlayerId), ct);
            return ToResult(result);
        })
        .WithName("GetTeamById")
        .WithSummary("Get team details and roster");

        // 6b. Get team profile (header, roster, stats, challenge eligibility, upcoming/recent matches)
        teams.MapGet("/{id:guid}/profile", async (
            Guid id,
            ClaimsPrincipal user,
            IQueryHandler<GetTeamProfileQuery, Result<TeamProfileDto>> handler,
            CancellationToken ct) =>
        {
            var requestingPlayerId = user.GetUserId();
            var result = await handler.HandleAsync(new GetTeamProfileQuery(id, requestingPlayerId), ct);
            return ToResult(result);
        })
        .WithName("GetTeamProfile")
        .WithSummary("Get full team profile including stats projection and roster");

        teams.MapPost("/{id:guid}/follow", async (
            Guid id,
            ClaimsPrincipal user,
            ICommandHandler<FollowTeamCommand, Result> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new FollowTeamCommand(id, user.GetUserId()!.Value), ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("FollowTeam")
        .WithSummary("Follow a public team on behalf of all teams the player actively belongs to");

        teams.MapDelete("/{id:guid}/follow", async (
            Guid id,
            ClaimsPrincipal user,
            ICommandHandler<UnfollowTeamCommand, Result> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new UnfollowTeamCommand(id, user.GetUserId()!.Value), ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("UnfollowTeam")
        .WithSummary("Stop all of the player's teams from following a team");

        teams.MapGet("/{id:guid}/followers", async (
            Guid id,
            ClaimsPrincipal user,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IQueryHandler<GetTeamFollowersQuery, Result<PagedList<TeamFollowedDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new GetTeamFollowersQuery(id, user.GetUserId()!.Value, page ?? 1, pageSize ?? 20), ct);
            return ToResult(result);
        })
        .WithName("GetTeamFollowers")
        .WithSummary("List public teams following this team");

        teams.MapGet("/stories/active", async (
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            MediaService media,
            IQueryHandler<GetTeamStoriesQuery, Result<PagedList<TeamStoryDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetTeamStoriesQuery(null, page ?? 1, pageSize ?? 20), ct);
            return ToResult(result.Map(list => list with
            {
                Items = list.Items.Select(story => story with
                {
                    MediaUrl = media.StoryUrl(story.MediaId, story.ExpiresAtUtc)
                }).ToArray()
            }));
        })
        .WithName("GetActiveTeamStories")
        .WithSummary("List active stories from public teams");

        teams.MapGet("/{id:guid}/stories", async (
            Guid id,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            MediaService media,
            IQueryHandler<GetTeamStoriesQuery, Result<PagedList<TeamStoryDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetTeamStoriesQuery(id, page ?? 1, pageSize ?? 20), ct);
            return ToResult(result.Map(list => list with
            {
                Items = list.Items.Select(story => story with
                {
                    MediaUrl = media.StoryUrl(story.MediaId, story.ExpiresAtUtc)
                }).ToArray()
            }));
        })
        .WithName("GetTeamStories")
        .WithSummary("List active stories for a public team");

        teams.MapPost("/{id:guid}/stories", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] CreateTeamStoryApiRequest request,
            MediaService media,
            ICommandHandler<CreateTeamStoryCommand, Result<TeamStoryDto>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            if (await media.FindOwnedReadyAsync(request.MediaId, playerId, MediaPurpose.TeamStory, ct) is null)
            {
                return Results.Problem(title: "Media.UploadNotReady", statusCode: StatusCodes.Status409Conflict);
            }

            var result = await handler.HandleAsync(new CreateTeamStoryCommand(id, request.MediaId, playerId), ct);
            if (result.IsFailure)
            {
                return ToResult(result);
            }

            await media.SetStoryExpirationAsync(request.MediaId, playerId, result.Value.ExpiresAtUtc, ct);
            return Results.Created($"/api/v1/teams/{id:D}/stories", result.Value with
            {
                MediaUrl = media.StoryUrl(result.Value.MediaId, result.Value.ExpiresAtUtc)
            });
        })
        .WithName("CreateTeamStory")
        .WithSummary("Publish an image story for a team; stories expire after 24 hours");

        teams.MapDelete("/{id:guid}/stories/{storyId:guid}", async (
            Guid id,
            Guid storyId,
            ClaimsPrincipal user,
            MediaService media,
            ICommandHandler<RemoveTeamStoryCommand, Result<Guid>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new RemoveTeamStoryCommand(id, storyId, user.GetUserId()!.Value), ct);
            if (result.IsFailure)
            {
                return ToResult(result);
            }

            await media.DeleteAsync(result.Value, ct);
            return Results.NoContent();
        })
        .WithName("RemoveTeamStory")
        .WithSummary("Remove an active team story and its uploaded media");

        // 6b. Save the shared team formation. Any active team member may update it; the profile controls visibility.
        teams.MapPut("/{id:guid}/tactics", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] SaveTeamTacticsApiRequest request,
            ICommandHandler<SaveTeamTacticsCommand, Result<TeamTacticsDto>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var command = new SaveTeamTacticsCommand(
                id,
                playerId,
                request.PlayersPerSide,
                request.FormationName,
                request.Slots);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("SaveTeamTactics")
        .WithSummary("Save the shared team formation and player positions");

        // 6c. Get team statistics projection
        teams.MapGet("/{id:guid}/stats", async (
            Guid id,
            IQueryHandler<GetTeamStatsQuery, Result<TeamStatsDto>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetTeamStatsQuery(id), ct);
            return ToResult(result);
        })
        .WithName("GetTeamStats")
        .WithSummary("Get projected team statistics (W/D/L, goals, win %, ranking)");

        // 6d. Request to join team
        teams.MapPost("/{id:guid}/join-requests", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] RequestToJoinTeamApiRequest? request,
            ICommandHandler<RequestToJoinTeamCommand, Result<TeamJoinRequestDto>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var command = new RequestToJoinTeamCommand(id, playerId, request?.Message);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status201Created);
        })
        .WithName("RequestToJoinTeam")
        .WithSummary("Submit a request to join a recruiting team");

        // 6e. List team join requests (Captain or ViceCaptain only)
        teams.MapGet("/{id:guid}/join-requests", async (
            Guid id,
            ClaimsPrincipal user,
            [FromQuery] JoinRequestStatus? status,
            IQueryHandler<GetTeamJoinRequestsQuery, Result<IReadOnlyList<TeamJoinRequestDto>>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var query = new GetTeamJoinRequestsQuery(id, playerId, status);
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .WithName("GetTeamJoinRequests")
        .WithSummary("List join requests for team (Captain or ViceCaptain only)");

        // 6f. Approve join request
        teams.MapPost("/{id:guid}/join-requests/{requestId:guid}/approve", async (
            Guid id,
            Guid requestId,
            ClaimsPrincipal user,
            ICommandHandler<ApproveJoinRequestCommand, Result> handler,
            CancellationToken ct) =>
        {
            var reviewerId = user.GetUserId()!.Value;
            var command = new ApproveJoinRequestCommand(id, requestId, reviewerId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("ApproveTeamJoinRequest")
        .WithSummary("Approve a join request (Captain or ViceCaptain only)");

        // 6g. Decline join request
        teams.MapPost("/{id:guid}/join-requests/{requestId:guid}/decline", async (
            Guid id,
            Guid requestId,
            ClaimsPrincipal user,
            ICommandHandler<DeclineJoinRequestCommand, Result> handler,
            CancellationToken ct) =>
        {
            var reviewerId = user.GetUserId()!.Value;
            var command = new DeclineJoinRequestCommand(id, requestId, reviewerId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("DeclineTeamJoinRequest")
        .WithSummary("Decline a join request (Captain or ViceCaptain only)");

        // 6h. Leave team
        teams.MapPost("/{id:guid}/leave", async (
            Guid id,
            ClaimsPrincipal user,
            ICommandHandler<LeaveTeamCommand, Result> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var command = new LeaveTeamCommand(id, playerId);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status204NoContent);
        })
        .WithName("LeaveTeam")
        .WithSummary("Leave team. A captain must transfer captaincy first, unless they are the only member: then the team is closed");

        // 6i. Update team settings (visibility, recruiting, challenges)
        teams.MapPut("/{id:guid}/settings", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] UpdateTeamSettingsRequest request,
            ICommandHandler<UpdateTeamSettingsCommand, Result> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new UpdateTeamSettingsCommand(
                id,
                callerId,
                request.IsPublic,
                request.IsRecruiting,
                request.IsOpenForChallenges);
            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("UpdateTeamSettings")
        .WithSummary("Update team visibility and recruitment settings (Captain or ViceCaptain only)");

        teams.MapPut("/{id:guid}/profile", async (
            Guid id,
            ClaimsPrincipal user,
            [FromBody] UpdateTeamProfileApiRequest request,
            MediaService media,
            ICommandHandler<UpdateTeamProfileCommand, Result> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            if (request.RemoveLogo && request.LogoMediaId.HasValue)
            {
                return Results.Problem(title: "Team.InvalidLogoChange", detail: "Choose a new logo or remove the current one.", statusCode: StatusCodes.Status400BadRequest);
            }

            string? logoUrl = null;
            if (request.LogoMediaId is { } logoMediaId)
            {
                if (await media.FindOwnedReadyAsync(logoMediaId, playerId, MediaPurpose.TeamLogo, ct) is null)
                {
                    return Results.Problem(title: "Media.NotFound", detail: "Upload the team logo first.", statusCode: StatusCodes.Status400BadRequest);
                }

                logoUrl = MediaService.PublicUrl(logoMediaId, "medium");
            }

            var result = await handler.HandleAsync(new UpdateTeamProfileCommand(
                id,
                playerId,
                request.Name,
                request.Description,
                request.City,
                request.Governorate,
                request.District,
                logoUrl,
                request.LogoMediaId.HasValue || request.RemoveLogo,
                request.TeamColor,
                request.IsPublic,
                request.IsRecruiting,
                request.IsOpenForChallenges), ct);
            return ToResult(result);
        })
        .WithName("UpdateTeamProfile")
        .WithSummary("Update team profile details and logo (Captain or ViceCaptain only)");

        // 6j. Team Leaderboard
        teams.MapGet("/leaderboard", async (
            [FromQuery] string? city,
            [FromQuery] string? governorate,
            IQueryHandler<Malabak.Modules.Teams.Application.Teams.Queries.GetTeamLeaderboard.GetTeamLeaderboardQuery, Result<PagedList<TeamLeaderboardEntryDto>>> handler,
            CancellationToken ct,
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null) =>
        {
            var query = new Malabak.Modules.Teams.Application.Teams.Queries.GetTeamLeaderboard.GetTeamLeaderboardQuery(
                city,
                governorate,
                page ?? 1,
                pageSize ?? 20);
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .AllowAnonymous()
        .WithName("GetTeamLeaderboard")
        .WithSummary("Get team competitive rankings leaderboard (overall or filtered by city/governorate)");

        // 6k. Submit fair-play report
        teams.MapPost("/{id:guid}/report", async (
            Guid id,
            [FromBody] SubmitFairPlayReportRequest request,
            ClaimsPrincipal user,
            ICommandHandler<Malabak.Modules.Teams.Application.Teams.FairPlay.SubmitReport.SubmitFairPlayReportCommand, Result<FairPlayReportDto>> handler,
            CancellationToken ct) =>
        {
            var callerId = user.GetUserId()!.Value;
            var command = new Malabak.Modules.Teams.Application.Teams.FairPlay.SubmitReport.SubmitFairPlayReportCommand(
                request.ReporterTeamId,
                callerId,
                id,
                request.Category,
                request.Description,
                request.MatchId,
                request.EvidenceUrls,
                request.ChallengeId);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result, StatusCodes.Status201Created);
        })
        .Audited("team.fair_play_report.submitted", "TeamFairPlayReport")
        .WithName("SubmitFairPlayReport")
        .WithSummary("Submit a fair-play violation report against a team (Captain or ViceCaptain only)");

        // 6l. Admin get fair-play reports queue
        moderation.MapGet("/reports", async (
            [FromQuery] FairPlayReportStatus? status,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IQueryHandler<Malabak.Modules.Teams.Application.Teams.FairPlay.GetReports.GetFairPlayReportsQuery, Result<PagedList<FairPlayReportDto>>> handler,
            CancellationToken ct) =>
        {
            var query = new Malabak.Modules.Teams.Application.Teams.FairPlay.GetReports.GetFairPlayReportsQuery(status, page, pageSize);
            var result = await handler.HandleAsync(query, ct);
            return ToResult(result);
        })
        .RequireAuthorization(Permissions.AdminDisputesResolve)
        .Produces<PagedList<FairPlayReportDto>>()
        .WithName("GetFairPlayReportsQueue")
        .WithSummary("Get fair-play reports queue for admin moderation (Admin only)");

        // 6m. Admin review fair-play report
        moderation.MapPost("/reports/{id:guid}/review", async (
            Guid id,
            [FromBody] ReviewFairPlayReportRequest request,
            ClaimsPrincipal user,
            ICommandHandler<Malabak.Modules.Teams.Application.Teams.FairPlay.ReviewReport.ReviewFairPlayReportCommand, Result<FairPlayReportDto>> handler,
            CancellationToken ct) =>
        {
            var adminId = user.GetUserId()!.Value;
            var command = new Malabak.Modules.Teams.Application.Teams.FairPlay.ReviewReport.ReviewFairPlayReportCommand(
                id,
                adminId,
                request.IsApproved,
                request.Penalty,
                request.PointsDeducted,
                request.AdminNotes);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .RequireAuthorization(Permissions.AdminDisputesResolve)
        .Audited("admin.fair_play_report.reviewed", "TeamFairPlayReport")
        .Produces<FairPlayReportDto>()
        .WithName("ReviewFairPlayReport")
        .WithSummary("Admin review fair-play report (approve with penalty or dismiss) (Admin only)");

        // 6n. Team appeal fair-play report
        teams.MapPost("/reports/{id:guid}/appeal", async (
            Guid id,
            [FromBody] AppealFairPlayReportRequest request,
            ClaimsPrincipal user,
            ICommandHandler<Malabak.Modules.Teams.Application.Teams.FairPlay.AppealReport.AppealFairPlayReportCommand, Result<FairPlayReportDto>> handler,
            CancellationToken ct) =>
        {
            var captainId = user.GetUserId()!.Value;
            var command = new Malabak.Modules.Teams.Application.Teams.FairPlay.AppealReport.AppealFairPlayReportCommand(
                id,
                captainId,
                request.AppealReason);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .WithName("AppealFairPlayReport")
        .WithSummary("Appeal an approved fair-play report penalty (Captain of reported team only)");

        // 6o. Admin resolve fair-play appeal
        moderation.MapPost("/reports/{id:guid}/appeal/resolve", async (
            Guid id,
            [FromBody] ResolveFairPlayAppealRequest request,
            ClaimsPrincipal user,
            ICommandHandler<Malabak.Modules.Teams.Application.Teams.FairPlay.ResolveAppeal.ResolveFairPlayAppealCommand, Result<FairPlayReportDto>> handler,
            CancellationToken ct) =>
        {
            var adminId = user.GetUserId()!.Value;
            var command = new Malabak.Modules.Teams.Application.Teams.FairPlay.ResolveAppeal.ResolveFairPlayAppealCommand(
                id,
                adminId,
                request.UpholdViolation,
                request.AdminNotes);

            var result = await handler.HandleAsync(command, ct);
            return ToResult(result);
        })
        .RequireAuthorization(Permissions.AdminDisputesResolve)
        .Audited("admin.fair_play_appeal.resolved", "TeamFairPlayReport")
        .Produces<FairPlayReportDto>()
        .WithName("ResolveFairPlayAppeal")
        .WithSummary("Admin resolve a fair-play report appeal (uphold or overturn) (Admin only)");

        // 7. My teams
        var me = app.MapGroup("/api/v{version:apiVersion}/me")
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1, 0)
            .RequireAuthorization(Permissions.TeamsParticipate)
            .WithTags("Teams");

        me.MapGet("/teams", async (
            ClaimsPrincipal user,
            IQueryHandler<GetMyTeamsQuery, Result<IReadOnlyList<TeamSummaryDto>>> handler,
            CancellationToken ct) =>
        {
            var playerId = user.GetUserId()!.Value;
            var result = await handler.HandleAsync(new GetMyTeamsQuery(playerId), ct);
            return ToResult(result);
        })
        .WithName("GetMyTeams")
        .WithSummary("List all teams where authenticated player is an active member");

        me.MapGet("/teams/following", async (
            ClaimsPrincipal user,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IQueryHandler<GetMyFollowedTeamsQuery, Result<PagedList<TeamFollowedDto>>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new GetMyFollowedTeamsQuery(user.GetUserId()!.Value, page ?? 1, pageSize ?? 20), ct);
            return ToResult(result);
        })
        .WithName("GetMyFollowedTeams")
        .WithSummary("List teams followed by any of the player's active teams with confirmed match counts");
    }

    private static IResult ToResult(Result result, int successStatus = StatusCodes.Status200OK)
    {
        if (result.IsSuccess)
        {
            return successStatus == StatusCodes.Status204NoContent
                ? Results.NoContent()
                : Results.Ok();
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

    public sealed record CreateTeamApiRequest(
        string Name,
        string? Description,
        string City,
        string Governorate,
        string? District,
        string? LogoUrl,
        string? CoverUrl,
        int? MinPreferredAge = null,
        int? MaxPreferredAge = null,
        bool? IsPublic = null,
        bool? IsRecruiting = null,
        bool? IsOpenForChallenges = null,
        Guid? LogoMediaId = null,
        string? TeamColor = null);

    public sealed record CreateInvitationApiRequest(int? ValidityDays, Guid? InvitedPlayerId = null);

    public sealed record CreateTeamStoryApiRequest(Guid MediaId);

    public sealed record UpdateTeamProfileApiRequest(
        string Name,
        string? Description,
        string City,
        string Governorate,
        string? District,
        Guid? LogoMediaId,
        bool RemoveLogo,
        string? TeamColor,
        bool IsPublic,
        bool IsRecruiting,
        bool IsOpenForChallenges);

    public sealed record AcceptTeamInvitationApiRequest(string InviteCode);

    public sealed record TransferCaptaincyApiRequest(Guid NewCaptainPlayerId);
    public sealed record CreateCaptaincyOfferApiRequest(Guid ToPlayerId);
    public sealed record RespondCaptaincyOfferApiRequest(bool Accept);

    /// <summary>2 = ViceCaptain, 3 = Member.</summary>
    public sealed record UpdateMemberRoleApiRequest(int Role);

    public sealed record SaveTeamTacticsApiRequest(
        int PlayersPerSide,
        string FormationName,
        IReadOnlyList<Guid?> Slots);

    public sealed record RequestToJoinTeamApiRequest(string? Message);
}
