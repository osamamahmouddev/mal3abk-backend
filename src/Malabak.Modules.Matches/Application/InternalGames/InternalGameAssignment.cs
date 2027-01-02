namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameAssignment(Guid PlayerId, Malabak.Modules.Matches.Domain.InternalGameSide Side, int? PositionIndex = null);
