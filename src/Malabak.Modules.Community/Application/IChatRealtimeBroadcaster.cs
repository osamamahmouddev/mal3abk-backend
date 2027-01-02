namespace Malabak.Modules.Community.Application;

public sealed record ChatRealtimeMessage(
    Guid Id,
    Guid RoomId,
    bool IsGlobal,
    Guid SenderUserId,
    string? SenderName,
    bool IsMine,
    string Body,
    DateTime CreatedAtUtc,
    Guid? TeamId,
    Guid? ReplyToMessageId,
    IReadOnlyList<ChatMentionDto> Mentions,
    bool SenderIsMalabakMemberVerified = false);

public sealed record ChatRealtimeReaction(Guid MessageId, Guid RoomId, bool IsGlobal, Guid UserId, string? Reaction, IReadOnlyList<ChatReactionCountDto> Items, Guid? TeamId);
public sealed record ChatRealtimeTyping(Guid RoomId, bool IsGlobal, Guid? TeamId, Guid UserId, string DisplayName, bool IsTyping);
public sealed record ChatRealtimeRoomRead(Guid RoomId, bool IsGlobal, Guid? TeamId, Guid ReaderUserId, DateTime ReadAtUtc);

public interface IChatRealtimeBroadcaster
{
    Task BroadcastMessageCreatedAsync(ChatRealtimeMessage message, CancellationToken cancellationToken = default);
    Task BroadcastMessageDeletedAsync(Guid roomId, bool isGlobal, Guid messageId, Guid actorUserId, CancellationToken cancellationToken = default);
    Task BroadcastUserBannedAsync(Guid? roomId, Guid userId, CancellationToken cancellationToken = default);
    Task BroadcastReactionAsync(ChatRealtimeReaction reaction, CancellationToken cancellationToken = default);
    Task BroadcastTypingAsync(ChatRealtimeTyping typing, CancellationToken cancellationToken = default);
    Task BroadcastRoomReadAsync(ChatRealtimeRoomRead read, CancellationToken cancellationToken = default);
}
