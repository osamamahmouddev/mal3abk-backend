using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.Teams.Following.GetMyFollowedTeams;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Following.GetTeamFollowers;

public sealed class GetTeamFollowersHandler :
    IQueryHandler<GetTeamFollowersQuery, Result<PagedList<TeamFollowedDto>>>
{
    private const int _maxPageSize = 50;
    private readonly ITeamsDbContext _dbContext;
    private readonly ITeamHeadToHeadProvider _headToHeadProvider;

    public GetTeamFollowersHandler(
        ITeamsDbContext dbContext,
        ITeamHeadToHeadProvider headToHeadProvider)
    {
        _dbContext = dbContext;
        _headToHeadProvider = headToHeadProvider;
    }

    public async Task<Result<PagedList<TeamFollowedDto>>> HandleAsync(
        GetTeamFollowersQuery query,
        CancellationToken cancellationToken = default)
    {
        var target = await _dbContext.Teams
            .AsNoTracking()
            .Where(team => team.Id == query.TeamId && !team.IsDeleted)
            .Select(team => new { team.Id, team.IsPublic })
            .FirstOrDefaultAsync(cancellationToken);
        if (target is null)
        {
            return Result.Failure<PagedList<TeamFollowedDto>>(TeamErrors.NotFound);
        }

        if (!target.IsPublic)
        {
            var isMember = await _dbContext.TeamMembers
                .AsNoTracking()
                .AnyAsync(member => member.TeamId == target.Id &&
                    member.PlayerId == query.RequestingPlayerId && member.IsActive, cancellationToken);
            if (!isMember)
            {
                return Result.Failure<PagedList<TeamFollowedDto>>(TeamErrors.NotFound);
            }
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, _maxPageSize);
        var followerTeamsQuery =
            (from follow in _dbContext.TeamFollows.AsNoTracking()
             join team in _dbContext.Teams.AsNoTracking() on follow.SourceTeamId equals team.Id
             where follow.TargetTeamId == target.Id && team.IsPublic && !team.IsDeleted
             select team).Distinct();

        var totalCount = await followerTeamsQuery.CountAsync(cancellationToken);
        var teams = await followerTeamsQuery
            .OrderBy(team => team.Name)
            .ThenBy(team => team.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(team => new { team.Id, team.Name, team.LogoUrl, team.City })
            .ToListAsync(cancellationToken);
        var matchCounts = await _headToHeadProvider.GetCompletedMatchCountsAsync(
            teams.Select(team => team.Id).ToArray(),
            [target.Id],
            cancellationToken);
        var items = teams.Select(team => new TeamFollowedDto(
            team.Id,
            team.Name,
            team.LogoUrl,
            team.City,
            matchCounts.GetValueOrDefault(team.Id))).ToArray();

        return Result.Success(new PagedList<TeamFollowedDto>(items, totalCount, page, pageSize));
    }
}
