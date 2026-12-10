namespace Malabak.SharedKernel.Contracts;

/// <summary>Team membership for other modules: any active member, not only the captains.</summary>
public interface ITeamMembershipChecker
{
    /// <summary>True when the player is an active member of the team and the team is not suspended.</summary>
    Task<bool> IsActiveMemberAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>The teams the player is an active member of.</summary>
    Task<IReadOnlySet<Guid>> GetActiveTeamIdsAsync(Guid playerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetActiveMemberPlayerIdsAsync(Guid teamId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Guid>>([]);
}
