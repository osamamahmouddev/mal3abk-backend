namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameAttendanceRequest(long Version, Malabak.Modules.Matches.Domain.MatchAttendanceStatus Status);
