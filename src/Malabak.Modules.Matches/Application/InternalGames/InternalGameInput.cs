namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameInput(string Title, string? Location, DateTime StartsAtUtc, DateTime ResponseDeadlineUtc, int DurationMinutes, int PlayersPerSide);
