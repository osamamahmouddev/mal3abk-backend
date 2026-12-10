using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatRoomReadState : Entity<Guid>
{
    public Guid RoomId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime LastReadAtUtc { get; private set; }

    private ChatRoomReadState()
    {
    }

    public static ChatRoomReadState Create(Guid id, Guid roomId, Guid userId, DateTime lastReadAtUtc) => new()
    {
        Id = id,
        RoomId = roomId,
        UserId = userId,
        LastReadAtUtc = lastReadAtUtc,
        CreatedAtUtc = lastReadAtUtc
    };

    public void MarkRead(DateTime lastReadAtUtc) => LastReadAtUtc = lastReadAtUtc;
}
