using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

public sealed class InternalGameParticipant : Entity<Guid>
{
    public Guid InternalGameId { get; private set; }
    public Guid PlayerId { get; private set; }
    public MatchAttendanceStatus? Attendance { get; private set; }
    public InternalGameSide? Side { get; private set; }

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
        if (status != MatchAttendanceStatus.Going) Side = null;
        UpdatedAtUtc = nowUtc;
    }

    internal void Assign(InternalGameSide? side, DateTime nowUtc)
    {
        Side = side;
        UpdatedAtUtc = nowUtc;
    }
}
