using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Common;

public sealed class TeamRecentFormProvider : ITeamRecentFormProvider
{
    private readonly IMatchesDbContext _dbContext;

    public TeamRecentFormProvider(IMatchesDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetLastFiveResultsAsync(
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken cancellationToken = default)
    {
        var ids = teamIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<string>>();
        }

        var confirmedMatches = _dbContext.Matches
            .AsNoTracking()
            .Where(match =>
                (ids.Contains(match.HomeTeamId) || ids.Contains(match.AwayTeamId)) &&
                match.Status == MatchStatus.Completed &&
                (match.ResultStatus == ResultVerificationStatus.Confirmed ||
                 match.ResultStatus == ResultVerificationStatus.AutoConfirmed) &&
                match.HomeScore.HasValue &&
                match.AwayScore.HasValue);

        var homeResults = confirmedMatches
            .Where(match => ids.Contains(match.HomeTeamId))
            .Select(match => new
            {
                TeamId = match.HomeTeamId,
                match.ScheduledStartUtc,
                Outcome = GetOutcome(match.HomeScore!.Value, match.AwayScore!.Value)
            });

        var awayResults = confirmedMatches
            .Where(match => ids.Contains(match.AwayTeamId))
            .Select(match => new
            {
                TeamId = match.AwayTeamId,
                match.ScheduledStartUtc,
                Outcome = GetOutcome(match.AwayScore!.Value, match.HomeScore!.Value)
            });

        var recentResults = await homeResults
            .Concat(awayResults)
            .GroupBy(result => result.TeamId)
            .SelectMany(group => group
                .OrderByDescending(result => result.ScheduledStartUtc)
                .Take(5))
            .ToListAsync(cancellationToken);

        return recentResults
            .GroupBy(result => result.TeamId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .OrderByDescending(result => result.ScheduledStartUtc)
                    .Select(result => result.Outcome)
                    .ToArray());
    }

    private static string GetOutcome(int goalsFor, int goalsAgainst)
    {
        if (goalsFor == goalsAgainst)
        {
            return "draw";
        }

        return goalsFor > goalsAgainst ? "win" : "loss";
    }
}
