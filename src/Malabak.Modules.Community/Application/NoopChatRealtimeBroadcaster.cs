namespace Malabak.Modules.Community.Application;

public sealed class NoopChatRealtimeBroadcaster : IChatRealtimeBroadcaster
{
    public Task BroadcastMessageCreatedAsync(ChatRealtimeMessage message, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task BroadcastMessageDeletedAsync(Guid roomId, bool isGlobal, Guid messageId, Guid actorUserId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task BroadcastUserBannedAsync(Guid? roomId, Guid userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BroadcastReactionAsync(ChatRealtimeReaction reaction, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BroadcastTypingAsync(ChatRealtimeTyping typing, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BroadcastRoomReadAsync(ChatRealtimeRoomRead read, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
