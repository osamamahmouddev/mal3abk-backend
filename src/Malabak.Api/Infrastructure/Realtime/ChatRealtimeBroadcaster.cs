using Malabak.Modules.Community.Application;
using Microsoft.AspNetCore.SignalR;

namespace Malabak.Api.Infrastructure.Realtime;

public sealed class ChatRealtimeBroadcaster : IChatRealtimeBroadcaster
{
    private readonly IHubContext<ChatHub, IChatHubClient> _hubContext;
    private readonly ILogger<ChatRealtimeBroadcaster> _logger;

    public ChatRealtimeBroadcaster(
        IHubContext<ChatHub, IChatHubClient> hubContext,
        ILogger<ChatRealtimeBroadcaster> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task BroadcastMessageCreatedAsync(ChatRealtimeMessage message, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = message.IsGlobal
                ? _hubContext.Clients.Group(ChatHub.GlobalGroupName)
                : _hubContext.Clients.Group(ChatHub.RoomGroupName(message.RoomId));
            await client.ChatMessageCreated(new ChatMessageCreatedNotification(
                message.Id,
                message.RoomId,
                message.SenderUserId,
                message.SenderName,
                message.IsMine,
                message.Body,
                message.CreatedAtUtc,
                message.IsGlobal,
                message.TeamId,
                message.ReplyToMessageId,
                message.Mentions,
                message.SenderIsMalabakMemberVerified));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to broadcast chat message {MessageId}", message.Id);
        }
    }

    public async Task BroadcastMessageDeletedAsync(Guid roomId, bool isGlobal, Guid messageId, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = isGlobal
                ? _hubContext.Clients.Group(ChatHub.GlobalGroupName)
                : _hubContext.Clients.Group(ChatHub.RoomGroupName(roomId));
            await client.ChatMessageDeleted(new ChatMessageDeletedNotification(roomId, messageId, actorUserId));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to broadcast deleted chat message {MessageId}", messageId);
        }
    }

    public async Task BroadcastUserBannedAsync(Guid? roomId, Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            await _hubContext.Clients.Group(ChatHub.UserGroupName(userId))
                .ChatUserBanned(new ChatUserBannedNotification(userId, roomId));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to broadcast chat ban for user {UserId}", userId);
        }
    }

    public async Task BroadcastReactionAsync(ChatRealtimeReaction reaction, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = reaction.IsGlobal
                ? _hubContext.Clients.Group(ChatHub.GlobalGroupName)
                : _hubContext.Clients.Group(ChatHub.RoomGroupName(reaction.RoomId));
            await client.ChatReactionUpdated(new ChatReactionUpdatedNotification(
                reaction.MessageId, reaction.RoomId, reaction.UserId, reaction.Reaction, reaction.Items,
                reaction.IsGlobal, reaction.TeamId));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to broadcast chat reaction for message {MessageId}", reaction.MessageId);
        }
    }

    public async Task BroadcastTypingAsync(ChatRealtimeTyping typing, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = typing.IsGlobal
                ? _hubContext.Clients.Group(ChatHub.GlobalGroupName)
                : _hubContext.Clients.Group(ChatHub.RoomGroupName(typing.RoomId));
            await client.ChatTyping(new ChatTypingNotification(
                typing.RoomId, typing.UserId, typing.DisplayName, typing.IsTyping, typing.IsGlobal, typing.TeamId));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to broadcast chat typing for user {UserId}", typing.UserId);
        }
    }

    public async Task BroadcastRoomReadAsync(ChatRealtimeRoomRead read, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = read.IsGlobal
                ? _hubContext.Clients.Group(ChatHub.GlobalGroupName)
                : _hubContext.Clients.Group(ChatHub.RoomGroupName(read.RoomId));
            await client.ChatRoomRead(new ChatRoomReadNotification(
                read.RoomId, read.IsGlobal, read.TeamId, read.ReaderUserId, read.ReadAtUtc));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to broadcast chat read for room {RoomId}", read.RoomId);
        }
    }
}
