using Malabak.Modules.Matches.Domain.Events;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

/// <summary>A private intra-team game; never participates in competitive results or bookings.</summary>
public sealed class InternalGame : Entity<Guid>
{
    public Guid TeamId { get; private set; }
    public Guid CreatedByPlayerId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Location { get; private set; }
    public DateTime StartsAtUtc { get; private set; }
    public DateTime ResponseDeadlineUtc { get; private set; }
    public int DurationMinutes { get; private set; }
    public int PlayersPerSide { get; private set; }
    public InternalGameStatus Status { get; private set; }
    public long Version { get; private set; }
    public string? CancellationReason { get; private set; }
    public DateTime? ReminderSentAtUtc { get; private set; }
    private readonly List<InternalGameParticipant> _participants = [];
    public IReadOnlyCollection<InternalGameParticipant> Participants => _participants.AsReadOnly();

    private InternalGame() { }

    public static Result<InternalGame> Create(Guid teamId, Guid playerId, string title, string? location,
        DateTime startsAtUtc, DateTime responseDeadlineUtc, int durationMinutes, int playersPerSide, DateTime nowUtc)
    {
        if (teamId == Guid.Empty || playerId == Guid.Empty || !Valid(title, location, startsAtUtc, responseDeadlineUtc, durationMinutes, playersPerSide, nowUtc))
            return Result.Failure<InternalGame>(InternalGameErrors.InvalidInput);
        var game = new InternalGame
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            CreatedByPlayerId = playerId,
            Title = title.Trim(),
            Location = location?.Trim(),
            StartsAtUtc = startsAtUtc,
            ResponseDeadlineUtc = responseDeadlineUtc,
            DurationMinutes = durationMinutes,
            PlayersPerSide = playersPerSide,
            Status = InternalGameStatus.Open,
            CreatedAtUtc = nowUtc
        };
        game.Changed("created", nowUtc);
        return game;
    }

    public Result Update(string title, string? location, DateTime startsAtUtc, DateTime deadlineUtc,
        int durationMinutes, int playersPerSide, DateTime nowUtc)
    {
        if (!CanManage(nowUtc)) return Result.Failure(InternalGameErrors.Closed);
        if (!Valid(title, location, startsAtUtc, deadlineUtc, durationMinutes, playersPerSide, nowUtc))
            return Result.Failure(InternalGameErrors.InvalidInput);
        var reset = startsAtUtc != StartsAtUtc || durationMinutes != DurationMinutes || location?.Trim() != Location;
        if (reset || playersPerSide != PlayersPerSide)
        {
            foreach (var member in _participants)
            {
                member.Assign(null, null, nowUtc);
                if (reset) member.Respond(null, nowUtc);
            }
            Status = InternalGameStatus.Open;
        }
        Title = title.Trim(); Location = location?.Trim(); StartsAtUtc = startsAtUtc;
        ResponseDeadlineUtc = deadlineUtc; DurationMinutes = durationMinutes; PlayersPerSide = playersPerSide;
        ReminderSentAtUtc = null;
        Changed(reset ? "rescheduled" : "updated", nowUtc);
        return Result.Success();
    }

    public Result Respond(Guid playerId, MatchAttendanceStatus status, DateTime nowUtc)
    {
        if (!CanManage(nowUtc) || nowUtc >= ResponseDeadlineUtc) return Result.Failure(InternalGameErrors.Closed);
        if (!Enum.IsDefined(status)) return Result.Failure(InternalGameErrors.InvalidInput);
        var member = _participants.Find(x => x.PlayerId == playerId);
        if (member is null)
        {
            member = InternalGameParticipant.Create(Id, playerId, nowUtc);
            _participants.Add(member);
        }
        var wasPlaying = member.Side is InternalGameSide.A or InternalGameSide.B;
        member.Respond(status, nowUtc);
        if (wasPlaying && status != MatchAttendanceStatus.Going && Status == InternalGameStatus.Finalized)
        {
            Status = InternalGameStatus.Open;
            Changed("reopened", nowUtc);
        }
        else Touch(nowUtc);
        return Result.Success();
    }

    public Result SetSquads(IReadOnlyDictionary<Guid, InternalGameSide> assignments, IReadOnlySet<Guid> activeMembers, DateTime nowUtc)
        => SetSquads(assignments.ToDictionary(x => x.Key, x => (x.Value, (int?)null)), activeMembers, nowUtc);

    public Result SetSquads(IReadOnlyDictionary<Guid, (InternalGameSide Side, int? PositionIndex)> assignments, IReadOnlySet<Guid> activeMembers, DateTime nowUtc)
    {
        if (!CanManage(nowUtc)) return Result.Failure(InternalGameErrors.Closed);
        if (assignments.Any(x => !Enum.IsDefined(x.Value.Side) || !activeMembers.Contains(x.Key) ||
            !_participants.Any(p => p.PlayerId == x.Key && p.Attendance == MatchAttendanceStatus.Going)) ||
            assignments.Count(x => x.Value.Side == InternalGameSide.A) > PlayersPerSide ||
            assignments.Count(x => x.Value.Side == InternalGameSide.B) > PlayersPerSide ||
            assignments.Any(x => x.Value.PositionIndex is < 0 || x.Value.PositionIndex >= PlayersPerSide ||
                (x.Value.Side == InternalGameSide.Bench && x.Value.PositionIndex.HasValue)) ||
            assignments.Where(x => x.Value.PositionIndex.HasValue)
                .GroupBy(x => (x.Value.Side, x.Value.PositionIndex))
                .Any(x => x.Count() > 1))
            return Result.Failure(InternalGameErrors.InvalidSquads);
        foreach (var member in _participants)
        {
            if (assignments.TryGetValue(member.PlayerId, out var assignment))
                member.Assign(assignment.Side, assignment.PositionIndex, nowUtc);
            else
                member.Assign(null, null, nowUtc);
        }
        var wasFinalized = Status == InternalGameStatus.Finalized;
        Status = InternalGameStatus.Open;
        if (wasFinalized) Changed("reopened", nowUtc); else Touch(nowUtc);
        return Result.Success();
    }

    public bool HasCompleteSquads(IReadOnlySet<Guid> activeMembers) =>
        _participants.Count(p => activeMembers.Contains(p.PlayerId) && p.Attendance == MatchAttendanceStatus.Going && p.Side == InternalGameSide.A) == PlayersPerSide &&
        _participants.Count(p => activeMembers.Contains(p.PlayerId) && p.Attendance == MatchAttendanceStatus.Going && p.Side == InternalGameSide.B) == PlayersPerSide;

    public void ReconcileMembers(IReadOnlySet<Guid> activeMembers, DateTime nowUtc)
    {
        var departed = _participants.Where(p => !activeMembers.Contains(p.PlayerId) && (p.Attendance.HasValue || p.Side.HasValue)).ToList();
        if (departed.Count == 0) return;
        var playingMemberLeft = departed.Any(p => p.Side is InternalGameSide.A or InternalGameSide.B);
        foreach (var member in departed) member.Respond(null, nowUtc);
        if (Status == InternalGameStatus.Finalized && playingMemberLeft)
        {
            Status = InternalGameStatus.Open;
            Changed("reopened", nowUtc);
        }
        else Touch(nowUtc);
    }

    public Result FinalizeSquads(IReadOnlySet<Guid> activeMembers, DateTime nowUtc)
    {
        if (!CanManage(nowUtc)) return Result.Failure(InternalGameErrors.Closed);
        if (!HasCompleteSquads(activeMembers)) return Result.Failure(InternalGameErrors.IncompleteSquads);
        if (Status == InternalGameStatus.Finalized) return Result.Success();
        Status = InternalGameStatus.Finalized;
        Changed("finalized", nowUtc);
        return Result.Success();
    }

    public Result Cancel(string reason, DateTime nowUtc)
    {
        if (Status is InternalGameStatus.Cancelled or InternalGameStatus.Completed || nowUtc >= StartsAtUtc.AddMinutes(DurationMinutes)) return Result.Failure(InternalGameErrors.Closed);
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) return Result.Failure(InternalGameErrors.ReasonRequired);
        CancellationReason = reason.Trim(); Status = InternalGameStatus.Cancelled;
        Changed("cancelled", nowUtc);
        return Result.Success();
    }

    public void SendReminder(DateTime nowUtc)
    {
        if (ReminderSentAtUtc.HasValue || !CanManage(nowUtc) || nowUtc >= ResponseDeadlineUtc) return;
        ReminderSentAtUtc = nowUtc;
        Changed("reminder", nowUtc);
    }

    public bool CanManage(DateTime nowUtc) => (Status is InternalGameStatus.Open or InternalGameStatus.Finalized) && nowUtc < StartsAtUtc;

    private void Touch(DateTime nowUtc) { Version++; UpdatedAtUtc = nowUtc; }
    private void Changed(string action, DateTime nowUtc)
    {
        Touch(nowUtc);
        RaiseDomainEvent(new InternalGameChangedDomainEvent(Guid.CreateVersion7(), nowUtc, Id, TeamId, Title, action));
    }
    private static bool Valid(string title, string? location, DateTime start, DateTime deadline, int duration, int size, DateTime now) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= 100 && (location is null || location.Length <= 250) &&
        start.Kind == DateTimeKind.Utc && deadline.Kind == DateTimeKind.Utc && start > now && deadline > now && deadline <= start &&
        duration is >= 30 and <= 240 && size is 5 or 7 or 11;
}
