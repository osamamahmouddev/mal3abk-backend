using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatBan : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public Guid? RoomId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime? ExpiresAtUtc { get; private set; }
    public Guid CreatedByUserId { get; private set; }

    private ChatBan()
    {
    }

    public static ChatBan Create(Guid id, Guid userId, Guid? roomId, string reason, DateTime? expiresAtUtc, Guid createdByUserId, DateTime nowUtc)
    {
        if (userId == Guid.Empty || createdByUserId == Guid.Empty || string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("A chat ban requires a user, reason and actor.");
        }

        return new ChatBan
        {
            Id = id,
            UserId = userId,
            RoomId = roomId,
            Reason = reason.Trim(),
            ExpiresAtUtc = expiresAtUtc,
            CreatedByUserId = createdByUserId,
            CreatedAtUtc = nowUtc
        };
    }
}
