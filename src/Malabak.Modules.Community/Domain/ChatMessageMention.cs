using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public enum ChatMentionType
{
    User = 1,
    Team = 2
}

public sealed class ChatMessageMention : Entity<Guid>
{
    public Guid MessageId { get; private set; }
    public Guid TargetId { get; private set; }
    public ChatMentionType Type { get; private set; }

    private ChatMessageMention() { }

    public static ChatMessageMention Create(Guid id, Guid messageId, Guid targetId, ChatMentionType type) => new()
    {
        Id = id,
        MessageId = messageId,
        TargetId = targetId,
        Type = type
    };
}
