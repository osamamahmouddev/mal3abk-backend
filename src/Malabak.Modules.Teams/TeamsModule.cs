using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.Teams.CreateTeam;
using Malabak.Modules.Teams.Application.Teams.Queries.CheckTeamNameAvailability;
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
using Malabak.Modules.Teams.Application.Teams.Stories.CreateTeamStory;
using Malabak.Modules.Teams.Application.Teams.Stories.GetTeamStories;
using Malabak.Modules.Teams.Application.Teams.Stories.RemoveTeamStory;
using Malabak.Modules.Teams.Application.Teams.Stories;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Infrastructure.Services;
using Malabak.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Malabak.Modules.Teams;

public static class TeamsModule
{
    public const string Schema = "teams";

    public static IServiceCollection AddTeamsModule(this IServiceCollection services)
    {
        services.AddScoped<Malabak.SharedKernel.Contracts.ISquadPromoCampaignService, Application.SquadPromo.SquadPromoCampaignService>();
        services.AddScoped<Malabak.SharedKernel.Events.IDomainEventHandler<Malabak.SharedKernel.Events.SquadPromoAccountRegisteredDomainEvent>, Application.SquadPromo.SquadPromoCampaignService>();
        services.AddScoped<Application.SquadPromo.ISquadPromoQualificationService, Application.SquadPromo.SquadPromoQualificationService>();
        services.AddScoped<Malabak.SharedKernel.Events.IDomainEventHandler<Domain.Events.TeamMemberJoinedDomainEvent>, Application.SquadPromo.SquadPromoQualificationService>();
        services.AddScoped<Malabak.SharedKernel.Contracts.ISquadPromoRewardService, Application.SquadPromo.SquadPromoRewardService>();
        services.AddScoped<Malabak.SharedKernel.Events.IDomainEventHandler<Domain.Events.SquadPromoQualifiedDomainEvent>, Application.SquadPromo.SquadPromoRewardIssuer>();
        services.AddScoped<Malabak.SharedKernel.Events.IDomainEventHandler<Malabak.SharedKernel.Events.SquadPromoBookingRewardConsumedDomainEvent>, Application.SquadPromoRewardRedemptionHandler>();
        // Domain services / generators
        services.AddScoped<ITeamSlugGenerator, TeamSlugGenerator>();
        services.AddScoped<Malabak.SharedKernel.Contracts.ITrashProvider, Application.Trash.TeamTrashProvider>();
        services.AddScoped<ITeamInviteCodeGenerator, TeamInviteCodeGenerator>();
        services.AddScoped<TeamCaptaincyChecker>();
        services.AddScoped<Malabak.SharedKernel.Contracts.ITeamCaptaincyChecker>(sp => sp.GetRequiredService<TeamCaptaincyChecker>());
        services.AddScoped<Malabak.SharedKernel.Contracts.ITeamMembershipChecker>(sp => sp.GetRequiredService<TeamCaptaincyChecker>());
        services.AddScoped<Malabak.SharedKernel.Contracts.IUserActivityProvider, Application.Admin.TeamUserActivityProvider>();
        services.AddScoped<Application.Admin.AdminTeamModerationService>();
        services.AddScoped<Malabak.SharedKernel.Contracts.ITeamMatchResultRecorder, TeamMatchResultRecorder>();
        services.AddScoped<Malabak.SharedKernel.Contracts.ITeamRankingRecalculator, TeamRankingRecalculator>();
        services.AddSingleton<Malabak.SharedKernel.Ranking.IRankingStrategy, Malabak.SharedKernel.Ranking.Glicko2RankingStrategy>();
        services.AddSingleton<Malabak.SharedKernel.Ranking.EloRankingStrategy>();
        services.AddSingleton<Malabak.SharedKernel.Ranking.Glicko2RankingStrategy>();
        services.AddSingleton<ILeaderboardCache, MemoryLeaderboardCache>();

        // Commands
        services.AddScoped<ICommandHandler<CreateTeamCommand, Result<TeamDetailDto>>, CreateTeamHandler>();
        services.AddScoped<ICommandHandler<FollowTeamCommand, Result>, FollowTeamHandler>();
        services.AddScoped<ICommandHandler<UnfollowTeamCommand, Result>, UnfollowTeamHandler>();
        services.AddScoped<IQueryHandler<GetMyFollowedTeamsQuery, Result<PagedList<TeamFollowedDto>>>, GetMyFollowedTeamsHandler>();
        services.AddScoped<IQueryHandler<GetTeamFollowersQuery, Result<PagedList<TeamFollowedDto>>>, GetTeamFollowersHandler>();
        services.AddScoped<ICommandHandler<CreateTeamStoryCommand, Result<TeamStoryDto>>, CreateTeamStoryHandler>();
        services.AddScoped<IQueryHandler<GetTeamStoriesQuery, Result<PagedList<TeamStoryDto>>>, GetTeamStoriesHandler>();
        services.AddScoped<ICommandHandler<RemoveTeamStoryCommand, Result<Guid>>, RemoveTeamStoryHandler>();
        services.AddScoped<IQueryHandler<CheckTeamNameAvailabilityQuery, Result<TeamNameAvailabilityDto>>, CheckTeamNameAvailabilityHandler>();
        services.AddScoped<ICommandHandler<CreateTeamInvitationCommand, Result<TeamInvitationDto>>, CreateTeamInvitationHandler>();
        services.AddScoped<ICommandHandler<AcceptTeamInvitationCommand, Result<TeamDetailDto>>, AcceptTeamInvitationHandler>();
        services.AddScoped<IQueryHandler<PreviewTeamInvitationQuery, Result<TeamInvitePreviewDto>>, PreviewTeamInvitationHandler>();
        services.AddScoped<IQueryHandler<GetPendingTeamInvitationsQuery, Result<IReadOnlyList<PendingTeamInvitationDto>>>, GetPendingTeamInvitationsHandler>();
        services.AddScoped<ICommandHandler<CancelTeamInvitationCommand, Result>, CancelTeamInvitationHandler>();
        services.AddScoped<ICommandHandler<RemoveTeamMemberCommand, Result>, RemoveTeamMemberHandler>();
        services.AddScoped<ICommandHandler<TransferCaptaincyCommand, Result>, TransferCaptaincyHandler>();
        services.AddScoped<ICommandHandler<CreateCaptaincyOfferCommand, Result<CaptaincyOfferDto>>, CreateCaptaincyOfferHandler>();
        services.AddScoped<ICommandHandler<RespondCaptaincyOfferCommand, Result<CaptaincyOfferDto>>, RespondCaptaincyOfferHandler>();
        services.AddScoped<ICommandHandler<CancelCaptaincyOfferCommand, Result>, CancelCaptaincyOfferHandler>();
        services.AddScoped<ICommandHandler<UpdateMemberRoleCommand, Result>, UpdateMemberRoleHandler>();
        services.AddScoped<ICommandHandler<RequestToJoinTeamCommand, Result<TeamJoinRequestDto>>, RequestToJoinTeamHandler>();
        services.AddScoped<ICommandHandler<ApproveJoinRequestCommand, Result>, ApproveJoinRequestHandler>();
        services.AddScoped<ICommandHandler<DeclineJoinRequestCommand, Result>, DeclineJoinRequestHandler>();
        services.AddScoped<ICommandHandler<LeaveTeamCommand, Result>, LeaveTeamHandler>();
        services.AddScoped<ICommandHandler<UpdateTeamSettingsCommand, Result>, UpdateTeamSettingsHandler>();
        services.AddScoped<ICommandHandler<UpdateTeamProfileCommand, Result>, UpdateTeamProfileHandler>();
        services.AddScoped<ICommandHandler<SaveTeamTacticsCommand, Result<TeamTacticsDto>>, SaveTeamTacticsHandler>();
        services.AddScoped<ICommandHandler<Application.Teams.FairPlay.SubmitReport.SubmitFairPlayReportCommand, Result<FairPlayReportDto>>, Application.Teams.FairPlay.SubmitReport.SubmitFairPlayReportHandler>();
        services.AddScoped<ICommandHandler<Application.Teams.FairPlay.ReviewReport.ReviewFairPlayReportCommand, Result<FairPlayReportDto>>, Application.Teams.FairPlay.ReviewReport.ReviewFairPlayReportHandler>();
        services.AddScoped<ICommandHandler<Application.Teams.FairPlay.AppealReport.AppealFairPlayReportCommand, Result<FairPlayReportDto>>, Application.Teams.FairPlay.AppealReport.AppealFairPlayReportHandler>();
        services.AddScoped<ICommandHandler<Application.Teams.FairPlay.ResolveAppeal.ResolveFairPlayAppealCommand, Result<FairPlayReportDto>>, Application.Teams.FairPlay.ResolveAppeal.ResolveFairPlayAppealHandler>();

        // Queries
        services.AddScoped<IQueryHandler<GetTeamByIdQuery, Result<TeamDetailDto>>, GetTeamByIdHandler>();
        services.AddScoped<IQueryHandler<GetMyTeamsQuery, Result<IReadOnlyList<TeamSummaryDto>>>, GetMyTeamsHandler>();
        services.AddScoped<IQueryHandler<DiscoverTeamsQuery, Result<PagedList<TeamDiscoveryDto>>>, DiscoverTeamsHandler>();
        services.AddScoped<IQueryHandler<GetTeamProfileQuery, Result<TeamProfileDto>>, GetTeamProfileHandler>();
        services.AddScoped<IQueryHandler<GetTeamStatsQuery, Result<TeamStatsDto>>, GetTeamStatsHandler>();
        services.AddScoped<IQueryHandler<GetTeamJoinRequestsQuery, Result<IReadOnlyList<TeamJoinRequestDto>>>, GetTeamJoinRequestsHandler>();
        services.AddScoped<IQueryHandler<GetPendingCaptaincyOfferQuery, Result<CaptaincyOfferDto?>>, GetPendingCaptaincyOfferHandler>();
        services.AddScoped<IQueryHandler<Application.Teams.Queries.GetTeamLeaderboard.GetTeamLeaderboardQuery, Result<PagedList<TeamLeaderboardEntryDto>>>, Application.Teams.Queries.GetTeamLeaderboard.GetTeamLeaderboardHandler>();
        services.AddScoped<IQueryHandler<Application.Teams.FairPlay.GetReports.GetFairPlayReportsQuery, Result<PagedList<FairPlayReportDto>>>, Application.Teams.FairPlay.GetReports.GetFairPlayReportsHandler>();

        return services;
    }
}
