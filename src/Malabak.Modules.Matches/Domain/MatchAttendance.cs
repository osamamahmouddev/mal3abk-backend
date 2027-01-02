using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

public sealed class MatchAttendance : Entity<Guid>
{
    public Guid MatchId { get; private set; }
    public Guid PlayerId { get; private set; }
    public MatchAttendanceStatus Status { get; private set; }

    private MatchAttendance()
    {
    }

    public static MatchAttendance Create(Guid matchId, Guid playerId, MatchAttendanceStatus status, DateTime nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            MatchId = matchId,
            PlayerId = playerId,
            Status = status,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public void ChangeStatus(MatchAttendanceStatus status, DateTime nowUtc)
    {
        Status = status;
        UpdatedAtUtc = nowUtc;
    }
}
