using Malabak.Modules.Matches.Application.Common;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Challenges.GetAllChallenges;

public sealed class GetAllChallengesHandler
    : IQueryHandler<GetAllChallengesQuery, Result<PagedList<GlobalChallengeDto>>>
{
    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;

    public GetAllChallengesHandler(
        IMatchesDbContext dbContext,
        ITeamCaptaincyChecker captaincyChecker)
    {
        _dbContext = dbContext;
        _captaincyChecker = captaincyChecker;
    }

    public async Task<Result<PagedList<GlobalChallengeDto>>> HandleAsync(
        GetAllChallengesQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 50 ? 20 : query.PageSize;

        var challengesQuery = _dbContext.TeamChallenges.AsNoTracking();
        if (query.Status.HasValue)
        {
            challengesQuery = challengesQuery.Where(c => c.Status == query.Status.Value);
        }

        var totalCount = await challengesQuery.CountAsync(cancellationToken);
        var challenges = await challengesQuery
            .OrderByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<GlobalChallengeDto>(challenges.Count);
        foreach (var challenge in challenges)
        {
            var challengerName = await _captaincyChecker.GetTeamNameAsync(
                challenge.ChallengerTeamId,
                cancellationToken) ?? "Challenger Team";
            var challengedName = await _captaincyChecker.GetTeamNameAsync(
                challenge.ChallengedTeamId,
                cancellationToken) ?? "Challenged Team";

            items.Add(new GlobalChallengeDto(
                challenge.Id,
                challenge.ChallengerTeamId,
                challengerName,
                challenge.ChallengedTeamId,
                challengedName,
                challenge.ProposedDateUtc,
                challenge.ProposedDurationMinutes,
                challenge.ProposedVenueName,
                challenge.Status,
                challenge.CreatedAtUtc));
        }

        return Result.Success(new PagedList<GlobalChallengeDto>(items, totalCount, page, pageSize));
    }
}
