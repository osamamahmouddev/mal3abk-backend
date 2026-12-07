using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Matches.GetUpcomingMatches;

public sealed class GetUpcomingMatchesHandler : IQueryHandler<GetUpcomingMatchesQuery, Result<PagedList<MatchDto>>>
{
    /// <summary>
    /// How long a finished match stays listed while its result is still missing or unverified,
    /// so captains can find it to report or confirm the score.
    /// </summary>
    public static readonly TimeSpan ResultGracePeriod = TimeSpan.FromDays(7);

    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;
    private readonly IClock _clock;
    private readonly ITeamMembershipChecker? _membership;

    public GetUpcomingMatchesHandler(
        IMatchesDbContext dbContext,
        ITeamCaptaincyChecker captaincyChecker,
        IClock clock,
        ITeamMembershipChecker? membership = null)
    {
        _dbContext = dbContext;
        _captaincyChecker = captaincyChecker;
        _clock = clock;
        _membership = membership;
    }

    public async Task<Result<PagedList<MatchDto>>> HandleAsync(GetUpcomingMatchesQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var oldestOpenEnd = _clock.UtcNow - ResultGracePeriod;
        var baseQuery = _dbContext.Matches
            .AsNoTracking()
            .Where(m => (m.Status == MatchStatus.Scheduled || m.Status == MatchStatus.InProgress)
                     && m.ScheduledEndUtc >= oldestOpenEnd);

        if (query.TeamId.HasValue && query.TeamId.Value != Guid.Empty)
        {
            var tid = query.TeamId.Value;
            baseQuery = baseQuery.Where(m => m.HomeTeamId == tid || m.AwayTeamId == tid);
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var matches = await baseQuery
            .OrderBy(m => m.ScheduledStartUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var viewerTeams = await ViewerTeams.GetAsync(_membership, query.ViewerPlayerId, cancellationToken);
        var dtoList = new List<MatchDto>(matches.Count);
        foreach (var match in matches)
        {
            var homeTeamName = await _captaincyChecker.GetTeamNameAsync(match.HomeTeamId, cancellationToken) ?? "Home Team";
            var awayTeamName = await _captaincyChecker.GetTeamNameAsync(match.AwayTeamId, cancellationToken) ?? "Away Team";
            dtoList.Add(MatchMapper.ToDto(match, homeTeamName, awayTeamName, viewerTeams.Plays(match)));
        }

        return Result.Success(new PagedList<MatchDto>(dtoList, totalCount, page, pageSize));
    }
}
