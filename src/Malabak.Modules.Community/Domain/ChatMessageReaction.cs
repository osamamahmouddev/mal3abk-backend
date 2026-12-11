using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatMessageReaction : Entity<Guid>
{
    public Guid MessageId { get; private set; }
    public Guid UserId { get; private set; }
    public string Reaction { get; private set; } = string.Empty;

    private ChatMessageReaction()
    {
    }

    public static ChatMessageReaction Create(Guid id, Guid messageId, Guid userId, string reaction, DateTime nowUtc) => new()
    {
        Id = id,
        MessageId = messageId,
        UserId = userId,
        Reaction = reaction,
        CreatedAtUtc = nowUtc
    };

    public void Change(string reaction, DateTime nowUtc)
    {
        Reaction = reaction;
        UpdatedAtUtc = nowUtc;
    }
}
