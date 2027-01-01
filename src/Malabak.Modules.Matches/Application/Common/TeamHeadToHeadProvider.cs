using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Common;

public sealed class TeamHeadToHeadProvider : ITeamHeadToHeadProvider
{
    private readonly IMatchesDbContext _dbContext;

    public TeamHeadToHeadProvider(IMatchesDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetCompletedMatchCountsAsync(
        IReadOnlyCollection<Guid> sourceTeamIds,
        IReadOnlyCollection<Guid> targetTeamIds,
        CancellationToken cancellationToken = default)
    {
        var sourceIds = sourceTeamIds.Distinct().ToArray();
        var targetIds = targetTeamIds.Distinct().ToArray();
        if (sourceIds.Length == 0 || targetIds.Length == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var completedMatches = await _dbContext.Matches
            .AsNoTracking()
            .Where(match =>
                ((sourceIds.Contains(match.HomeTeamId) && targetIds.Contains(match.AwayTeamId)) ||
                 (sourceIds.Contains(match.AwayTeamId) && targetIds.Contains(match.HomeTeamId))) &&
                match.Status == MatchStatus.Completed &&
                (match.ResultStatus == ResultVerificationStatus.Confirmed || match.ResultStatus == ResultVerificationStatus.AutoConfirmed) &&
                match.HomeScore.HasValue && match.AwayScore.HasValue)
            .Select(match => new { match.HomeTeamId, match.AwayTeamId })
            .ToListAsync(cancellationToken);

        var targetMatches = completedMatches.SelectMany(match => new[]
        {
            sourceIds.Contains(match.HomeTeamId) && targetIds.Contains(match.AwayTeamId) ? match.AwayTeamId : (Guid?)null,
            sourceIds.Contains(match.AwayTeamId) && targetIds.Contains(match.HomeTeamId) ? match.HomeTeamId : (Guid?)null
        }).Where(teamId => teamId.HasValue).Select(teamId => teamId!.Value);

        return targetMatches.GroupBy(teamId => teamId)
            .ToDictionary(group => group.Key, group => group.Count());
    }
}
