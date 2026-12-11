using Malabak.Modules.Identity.Application.Profile;
using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure.Profile;

/// <summary>
/// Supplies privacy-safe public profile totals without exposing team membership details,
/// booking data, or match participants.
/// </summary>
public sealed class PublicPlayerStatsSummaryProvider : IPlayerStatsSummaryProvider
{
    private readonly IMatchesDbContext _matchesDbContext;
    private readonly ITeamMembershipChecker _membershipChecker;

    public PublicPlayerStatsSummaryProvider(
        IMatchesDbContext matchesDbContext,
        ITeamMembershipChecker membershipChecker)
    {
        _matchesDbContext = matchesDbContext;
        _membershipChecker = membershipChecker;
    }

    public async Task<PlayerStatsSummary?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var teamIds = await _membershipChecker.GetActiveTeamIdsAsync(
            userId,
            cancellationToken);
        if (teamIds.Count == 0)
        {
            return new PlayerStatsSummary(0, 0);
        }

        var matchesPlayed = await _matchesDbContext.Matches
            .AsNoTracking()
            .CountAsync(
                match => match.Status != MatchStatus.Cancelled &&
                    (teamIds.Contains(match.HomeTeamId) ||
                     teamIds.Contains(match.AwayTeamId)),
                cancellationToken);

        return new PlayerStatsSummary(matchesPlayed, teamIds.Count);
    }
}
