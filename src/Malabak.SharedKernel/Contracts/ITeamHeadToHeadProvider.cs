namespace Malabak.SharedKernel.Contracts;

public interface ITeamHeadToHeadProvider
{
    Task<IReadOnlyDictionary<Guid, int>> GetCompletedMatchCountsAsync(
        IReadOnlyCollection<Guid> sourceTeamIds,
        IReadOnlyCollection<Guid> targetTeamIds,
        CancellationToken cancellationToken = default);
}
