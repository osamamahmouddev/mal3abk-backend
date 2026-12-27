namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameActionRequest(long Version, string? Reason = null);
