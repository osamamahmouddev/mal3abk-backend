namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameSquadsRequest(long Version, IReadOnlyList<InternalGameAssignment> Assignments);
