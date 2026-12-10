namespace Malabak.Modules.Community.Application;

public sealed record ChatRealtimeMessage(
    Guid Id,
    Guid RoomId,
    bool IsGlobal,
    Guid SenderUserId,
    string Body,
    DateTime CreatedAtUtc,
    Guid? TeamId,
    Guid? ReplyToMessageId,
    IReadOnlyList<ChatMentionDto> Mentions);

public interface IChatRealtimeBroadcaster
{
    Task BroadcastMessageCreatedAsync(ChatRealtimeMessage message, CancellationToken cancellationToken = default);
    Task BroadcastMessageDeletedAsync(Guid roomId, bool isGlobal, Guid messageId, Guid actorUserId, CancellationToken cancellationToken = default);
    Task BroadcastUserBannedAsync(Guid? roomId, Guid userId, CancellationToken cancellationToken = default);
}
