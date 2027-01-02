namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameUpdate(long Version, string Title, string? Location, DateTime StartsAtUtc, DateTime ResponseDeadlineUtc, int DurationMinutes, int PlayersPerSide);
