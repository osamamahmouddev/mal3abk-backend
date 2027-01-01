using Malabak.Modules.Teams.Application.Common;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Following.GetMyFollowedTeams;

public sealed class GetMyFollowedTeamsHandler : IQueryHandler<GetMyFollowedTeamsQuery, Result<PagedList<TeamFollowedDto>>>
{
    private const int _maxPageSize = 50;
    private readonly ITeamsDbContext _dbContext;
    private readonly ITeamHeadToHeadProvider _headToHeadProvider;

    public GetMyFollowedTeamsHandler(ITeamsDbContext dbContext, ITeamHeadToHeadProvider headToHeadProvider)
    {
        _dbContext = dbContext;
        _headToHeadProvider = headToHeadProvider;
    }

    public async Task<Result<PagedList<TeamFollowedDto>>> HandleAsync(GetMyFollowedTeamsQuery query, CancellationToken cancellationToken = default)
    {
        var sourceTeamIds = await _dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.PlayerId == query.RequestingPlayerId && member.IsActive)
            .Select(member => member.TeamId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        if (sourceTeamIds.Length == 0)
        {
            return Result.Success(new PagedList<TeamFollowedDto>([], 0, 1, Math.Clamp(query.PageSize, 1, _maxPageSize)));
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, _maxPageSize);
        var followedTeamsQuery = (from follow in _dbContext.TeamFollows.AsNoTracking()
                                  join team in _dbContext.Teams.AsNoTracking() on follow.TargetTeamId equals team.Id
                                  where sourceTeamIds.Contains(follow.SourceTeamId) && team.IsPublic && !team.IsDeleted
                                  select team).Distinct();

        var totalCount = await followedTeamsQuery.CountAsync(cancellationToken);
        var teams = await followedTeamsQuery
            .OrderBy(team => team.Name)
            .ThenBy(team => team.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(team => new { team.Id, team.Name, team.LogoUrl, team.City })
            .ToListAsync(cancellationToken);

        var matchCounts = await _headToHeadProvider.GetCompletedMatchCountsAsync(
            sourceTeamIds,
            teams.Select(team => team.Id).ToArray(),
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
