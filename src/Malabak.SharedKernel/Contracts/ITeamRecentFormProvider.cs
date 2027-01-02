namespace Malabak.SharedKernel.Contracts;

/// <summary>Reads the most recent confirmed match outcomes for a page of teams.</summary>
public interface ITeamRecentFormProvider
{
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetLastFiveResultsAsync(
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken cancellationToken = default);
}
