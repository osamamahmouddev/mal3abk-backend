using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatMessage : Entity<Guid>
{
    public const int MaxBodyLength = 500;

    public Guid RoomId { get; private set; }
    public Guid SenderUserId { get; private set; }
    public Guid? ReplyToMessageId { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public ChatMessageStatus Status { get; private set; } = ChatMessageStatus.Active;

    private ChatMessage()
    {
    }

    public static ChatMessage Create(
        Guid id,
        Guid roomId,
        Guid senderUserId,
        string body,
        DateTime nowUtc,
        Guid? replyToMessageId = null)
    {
        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("A chat message requires a room id.", nameof(roomId));
        }

        if (senderUserId == Guid.Empty)
        {
            throw new ArgumentException("A chat message requires a sender.", nameof(senderUserId));
        }

        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > MaxBodyLength)
        {
            throw new ArgumentException($"Chat message body must be between 1 and {MaxBodyLength} characters.", nameof(body));
        }

        return new ChatMessage
        {
            Id = id,
            RoomId = roomId,
            SenderUserId = senderUserId,
            ReplyToMessageId = replyToMessageId,
            Body = body.Trim(),
            CreatedAtUtc = nowUtc
        };
    }

    public void MarkDeleted(DateTime nowUtc)
    {
        Status = ChatMessageStatus.Deleted;
        SoftDelete(nowUtc);
    }
}
