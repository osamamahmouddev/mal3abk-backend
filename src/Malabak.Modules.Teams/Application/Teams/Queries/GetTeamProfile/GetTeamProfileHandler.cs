using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Queries.GetTeamProfile;

public sealed class GetTeamProfileHandler : IQueryHandler<GetTeamProfileQuery, Result<TeamProfileDto>>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IUserAccountsContract? _accounts;

    public GetTeamProfileHandler(ITeamsDbContext dbContext, IUserAccountsContract? accounts = null)
    {
        _accounts = accounts;
        _dbContext = dbContext;
    }

    public async Task<Result<TeamProfileDto>> HandleAsync(GetTeamProfileQuery query, CancellationToken cancellationToken = default)
    {
        var team = await _dbContext.Teams
            .Include(t => t.Members)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == query.TeamId, cancellationToken);

        if (team is null)
        {
            return Result.Failure<TeamProfileDto>(TeamErrors.NotFound);
        }

        var isCallerMember = query.RequestingPlayerId.HasValue &&
            team.Members.Any(m => m.PlayerId == query.RequestingPlayerId.Value && m.IsActive);

        string? pendingInviteCode = null;
        if (!isCallerMember && query.RequestingPlayerId.HasValue)
        {
            pendingInviteCode = await _dbContext.TeamInvitations
                .AsNoTracking()
                .Where(i => i.TeamId == team.Id && i.InvitedPlayerId == query.RequestingPlayerId.Value && i.Status == TeamInvitationStatus.Pending)
                .OrderByDescending(i => i.CreatedAtUtc)
                .Select(i => i.InviteCode)
                .FirstOrDefaultAsync(cancellationToken);
        }

        // Privacy rule: private teams are hidden unless caller is a member or has a pending invitation
        if (!team.IsPublic && !isCallerMember && pendingInviteCode is null)
        {
            return Result.Failure<TeamProfileDto>(TeamErrors.NotFound);
        }

        // Project rank based on team rating
        var rank = 1 + await _dbContext.Teams
            .CountAsync(t => t.Rating > team.Rating && !t.IsDeleted, cancellationToken);

        var profile = TeamMapper.ToProfileDto(team, rank, query.RequestingPlayerId);
        var followerTeamCount = await (
            from follow in _dbContext.TeamFollows.AsNoTracking()
            join followerTeam in _dbContext.Teams.AsNoTracking()
                on follow.SourceTeamId equals followerTeam.Id
            where follow.TargetTeamId == team.Id && followerTeam.IsPublic && !followerTeam.IsDeleted
            select follow.SourceTeamId)
            .Distinct()
            .CountAsync(cancellationToken);
        var isFollowedByCallerTeams = false;
        var isFollowingCallerTeams = false;
        if (query.RequestingPlayerId.HasValue)
        {
            var callerTeamIds = await _dbContext.TeamMembers
                .AsNoTracking()
                .Where(member => member.PlayerId == query.RequestingPlayerId.Value && member.IsActive)
                .Select(member => member.TeamId)
                .Distinct()
                .ToArrayAsync(cancellationToken);

            isFollowedByCallerTeams = await _dbContext.TeamFollows
                .AsNoTracking()
                .AnyAsync(follow => callerTeamIds.Contains(follow.SourceTeamId) && follow.TargetTeamId == team.Id, cancellationToken);

            isFollowingCallerTeams = await _dbContext.TeamFollows
                .AsNoTracking()
                .AnyAsync(follow => follow.SourceTeamId == team.Id && callerTeamIds.Contains(follow.TargetTeamId), cancellationToken);
        }

        return Result.Success(profile with
        {
            Roster = await profile.Roster.WithPublicProfilesAsync(_accounts, cancellationToken),
            PendingInviteCode = pendingInviteCode,
            IsFollowedByCallerTeams = isFollowedByCallerTeams,
            FollowerTeamCount = followerTeamCount,
            IsFollowingCallerTeams = isFollowingCallerTeams
        });
    }
}
