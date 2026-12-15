using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

public sealed class ChallengeEvent : Entity<Guid>
{
    public Guid ChallengeId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public Guid? ActorTeamId { get; private set; }
    public Guid? ActorPlayerId { get; private set; }
    public DateTime? ProposedDateUtc { get; private set; }
    public string? Reason { get; private set; }

    private ChallengeEvent()
    {
    }

    public static ChallengeEvent Create(
        Guid challengeId,
        string eventType,
        Guid? actorTeamId,
        Guid? actorPlayerId,
        DateTime occurredAtUtc,
        DateTime? proposedDateUtc = null,
        string? reason = null) => new()
        {
            Id = Guid.CreateVersion7(),
            ChallengeId = challengeId,
            EventType = eventType,
            ActorTeamId = actorTeamId,
            ActorPlayerId = actorPlayerId,
            ProposedDateUtc = proposedDateUtc,
            Reason = reason?.Trim(),
            CreatedAtUtc = occurredAtUtc
        };
}
