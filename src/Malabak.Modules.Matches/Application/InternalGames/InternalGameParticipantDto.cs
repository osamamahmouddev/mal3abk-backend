namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameParticipantDto(Guid PlayerId, string PlayerName, string? AvatarUrl, bool IsMe, Malabak.Modules.Matches.Domain.MatchAttendanceStatus? Attendance, Malabak.Modules.Matches.Domain.InternalGameSide? Side, int? PositionIndex);
