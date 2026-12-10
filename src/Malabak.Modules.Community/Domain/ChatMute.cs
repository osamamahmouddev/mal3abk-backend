using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatMute : Entity<Guid>
{
    public Guid RoomId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime? MutedUntilUtc { get; private set; }

    private ChatMute() { }

    public static ChatMute Create(Guid id, Guid roomId, Guid userId, DateTime? mutedUntilUtc, DateTime nowUtc) => new()
    {
        Id = id,
        RoomId = roomId,
        UserId = userId,
        MutedUntilUtc = mutedUntilUtc,
        CreatedAtUtc = nowUtc
    };

    public void Update(DateTime? mutedUntilUtc) => MutedUntilUtc = mutedUntilUtc;
}
