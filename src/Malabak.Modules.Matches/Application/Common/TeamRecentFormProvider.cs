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

        var confirmedMatches = await _dbContext.Matches
            .AsNoTracking()
            .Where(match =>
                (ids.Contains(match.HomeTeamId) || ids.Contains(match.AwayTeamId)) &&
                match.Status == MatchStatus.Completed &&
                (match.ResultStatus == ResultVerificationStatus.Confirmed ||
                 match.ResultStatus == ResultVerificationStatus.AutoConfirmed) &&
                match.HomeScore.HasValue &&
                match.AwayScore.HasValue)
            .Select(match => new
            {
                match.HomeTeamId,
                match.AwayTeamId,
                match.ScheduledStartUtc,
                HomeScore = match.HomeScore!.Value,
                AwayScore = match.AwayScore!.Value
            })
            .ToListAsync(cancellationToken);

        // EF cannot translate the outcome helper followed by Concat/GroupBy/Take.
        // Fetch only the needed columns, then calculate each team's latest form.
        var recentResults = confirmedMatches
            .SelectMany(match => new[]
            {
                (TeamId: match.HomeTeamId, match.ScheduledStartUtc,
                    Outcome: GetOutcome(match.HomeScore, match.AwayScore)),
                (TeamId: match.AwayTeamId, match.ScheduledStartUtc,
                    Outcome: GetOutcome(match.AwayScore, match.HomeScore))
            })
            .Where(result => ids.Contains(result.TeamId));

        return recentResults
            .GroupBy(result => result.TeamId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .OrderByDescending(result => result.ScheduledStartUtc)
                    .Take(5)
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
