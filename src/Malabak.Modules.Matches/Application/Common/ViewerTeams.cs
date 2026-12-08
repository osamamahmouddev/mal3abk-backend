using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel.Contracts;

namespace Malabak.Modules.Matches.Application.Common;

/// <summary>The teams the viewer plays for, to decide who sees an external venue's location and number.</summary>
public sealed class ViewerTeams
{
    private static readonly ViewerTeams _none = new(new HashSet<Guid>());
    private readonly IReadOnlySet<Guid> _teamIds;

    private ViewerTeams(IReadOnlySet<Guid> teamIds)
    {
        _teamIds = teamIds;
    }

    public static async Task<ViewerTeams> GetAsync(ITeamMembershipChecker? membership, Guid? viewerPlayerId, CancellationToken cancellationToken) =>
        membership is null || viewerPlayerId is not { } playerId || playerId == Guid.Empty
            ? _none
            : new ViewerTeams(await membership.GetActiveTeamIdsAsync(playerId, cancellationToken));

    public bool Plays(Match match) => _teamIds.Contains(match.HomeTeamId) || _teamIds.Contains(match.AwayTeamId);
}
