using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

public sealed class InternalGameParticipant : Entity<Guid>
{
    public Guid InternalGameId { get; private set; }
    public Guid PlayerId { get; private set; }
    public MatchAttendanceStatus? Attendance { get; private set; }
    public InternalGameSide? Side { get; private set; }
    public int? PositionIndex { get; private set; }

    private InternalGameParticipant() { }

    internal static InternalGameParticipant Create(Guid gameId, Guid playerId, DateTime nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        InternalGameId = gameId,
        PlayerId = playerId,
        CreatedAtUtc = nowUtc
    };

    internal void Respond(MatchAttendanceStatus? status, DateTime nowUtc)
    {
        Attendance = status;
        if (status != MatchAttendanceStatus.Going)
        {
            Side = null;
            PositionIndex = null;
        }
        UpdatedAtUtc = nowUtc;
    }

    internal void Assign(InternalGameSide? side, int? positionIndex, DateTime nowUtc)
    {
        Side = side;
        PositionIndex = side is InternalGameSide.A or InternalGameSide.B
            ? positionIndex
            : null;
        UpdatedAtUtc = nowUtc;
    }
}
