namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGameDto(Guid Id, Guid TeamId, string Title, string? Location, DateTime StartsAtUtc, DateTime ResponseDeadlineUtc,
    int DurationMinutes, int PlayersPerSide, Malabak.Modules.Matches.Domain.InternalGameStatus Status,
    long Version, string? CancellationReason, bool CanManage, bool CanRespond, bool CanFinalize, bool CanCancel,
    IReadOnlyList<InternalGameParticipantDto> Participants);
