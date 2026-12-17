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

        // Privacy rule: private teams are hidden unless caller is a member or has a pending invitation
        if (!team.IsPublic && !isCallerMember)
        {
            var isInvited = query.RequestingPlayerId.HasValue && await _dbContext.TeamInvitations.AnyAsync(
                i => i.TeamId == team.Id && i.InvitedPlayerId == query.RequestingPlayerId.Value && i.Status == TeamInvitationStatus.Pending,
                cancellationToken);
            if (!isInvited)
            {
                return Result.Failure<TeamProfileDto>(TeamErrors.NotFound);
            }
        }

        // Project rank based on team rating
        var rank = 1 + await _dbContext.Teams
            .CountAsync(t => t.Rating > team.Rating && !t.IsDeleted, cancellationToken);

        var profile = TeamMapper.ToProfileDto(team, rank, query.RequestingPlayerId);

        return Result.Success(profile with { Roster = await profile.Roster.WithPublicProfilesAsync(_accounts, cancellationToken) });
    }
}
