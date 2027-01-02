using System.Collections.Concurrent;
using Malabak.Api.Infrastructure.Authorization;
using Malabak.Modules.Community.Application;
using Malabak.Modules.Community.Application.Common;
using Malabak.Modules.Community.Domain;
using Malabak.Modules.Community.Infrastructure;
using Malabak.SharedKernel.Authorization;
using Malabak.SharedKernel.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure.Realtime;

public sealed record ChatMessageCreatedNotification(
    Guid Id,
    Guid RoomId,
    Guid SenderUserId,
    string? SenderName,
    bool IsMine,
    string Body,
    DateTime CreatedAtUtc,
    bool IsGlobal,
    Guid? TeamId,
    Guid? ReplyToMessageId,
    IReadOnlyList<ChatMentionDto> Mentions,
    bool SenderIsMalabakMemberVerified = false);

public sealed record ChatMessageDeletedNotification(
    Guid RoomId,
    Guid MessageId,
    Guid ActorUserId);

public sealed record ChatUserBannedNotification(Guid UserId, Guid? RoomId);
public sealed record ChatReactionUpdatedNotification(Guid MessageId, Guid RoomId, Guid UserId, string? Reaction, IReadOnlyList<ChatReactionCountDto> Items, bool IsGlobal, Guid? TeamId);
public sealed record ChatTypingNotification(Guid RoomId, Guid UserId, string DisplayName, bool IsTyping, bool IsGlobal, Guid? TeamId);
public sealed record ChatPresenceNotification(Guid RoomId, Guid UserId, Guid TeamId, bool IsOnline);
public sealed record ChatRoomReadNotification(Guid RoomId, bool IsGlobal, Guid? TeamId, Guid ReaderUserId, DateTime ReadAtUtc);

public interface IChatHubClient
{
    Task ChatMessageCreated(ChatMessageCreatedNotification notification);
    Task ChatMessageDeleted(ChatMessageDeletedNotification notification);
    Task ChatUserBanned(ChatUserBannedNotification notification);
    Task ChatReactionUpdated(ChatReactionUpdatedNotification notification);
    Task ChatTyping(ChatTypingNotification notification);
    Task ChatPresenceChanged(ChatPresenceNotification notification);
    Task ChatPresenceSnapshot(IReadOnlyList<ChatPresenceNotification> notifications);
    Task ChatRoomRead(ChatRoomReadNotification notification);
}

[Authorize(AuthenticationSchemes = RealtimeAuthenticationExtensions.WsTicketScheme)]
public sealed class ChatHub : Hub<IChatHubClient>
{
    private sealed record DirectPresence(Guid UserId, Guid TeamId);

    // Presence is deliberately ephemeral: it is only a hint for the open direct-chat screen and is never persisted.
    // The room is still authoritative for messages and notifications.
    private static readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, DirectPresence>> _directPresenceByRoom = new();
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, byte>> _roomsByConnection = new();

    private readonly CommunityDbContext _dbContext;
    private readonly ITeamMembershipChecker _membershipChecker;
    private readonly ITeamCaptaincyChecker _captaincyChecker;
    private readonly IUserAccountsContract _accounts;
    private readonly IChatRealtimeBroadcaster _broadcaster;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(
        CommunityDbContext dbContext,
        ITeamMembershipChecker membershipChecker,
        ITeamCaptaincyChecker captaincyChecker,
        IUserAccountsContract accounts,
        IChatRealtimeBroadcaster broadcaster,
        ILogger<ChatHub> logger)
    {
        _dbContext = dbContext;
        _membershipChecker = membershipChecker;
        _captaincyChecker = captaincyChecker;
        _accounts = accounts;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = RequireUserId();
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroupName(userId));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (_roomsByConnection.TryRemove(Context.ConnectionId, out var rooms))
        {
            foreach (var roomId in rooms.Keys)
            {
                await RemoveDirectPresenceAsync(roomId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    [HubMethodName("JoinGlobalRoom")]
    public async Task JoinGlobalRoomAsync()
    {
        var userId = RequireUserId();
        await Groups.AddToGroupAsync(Context.ConnectionId, GlobalGroupName);
        _logger.LogDebug("User {UserId} joined global chat on connection {ConnectionId}", userId, Context.ConnectionId);
    }

    [HubMethodName("JoinTeamRoom")]
    public async Task JoinTeamRoomAsync(Guid teamId)
    {
        var userId = RequireUserId();
        if (teamId == Guid.Empty || !await _membershipChecker.IsActiveMemberAsync(teamId, userId, Context.ConnectionAborted))
        {
            throw new HubException("Forbidden: You are not an active team member.");
        }

        var roomId = await _dbContext.ChatRooms.AsNoTracking()
            .Where(room => room.Type == ChatRoomType.Team && room.TeamId == teamId)
            .Select(room => (Guid?)room.Id)
            .FirstOrDefaultAsync(Context.ConnectionAborted);
        if (!roomId.HasValue)
        {
            throw new HubException("Chat room not found.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, RoomGroupName(roomId.Value));
        _logger.LogDebug("User {UserId} joined team chat room {RoomId}", userId, roomId.Value);
    }

    [HubMethodName("LeaveTeamRoom")]
    public async Task LeaveTeamRoomAsync(Guid teamId)
    {
        if (teamId != Guid.Empty)
        {
            var roomId = await _dbContext.ChatRooms.AsNoTracking()
                .Where(room => room.Type == ChatRoomType.Team && room.TeamId == teamId)
                .Select(room => (Guid?)room.Id)
                .FirstOrDefaultAsync(Context.ConnectionAborted);
            if (roomId.HasValue)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, RoomGroupName(roomId.Value));
            }
        }
    }

    [HubMethodName("JoinTeamDirectRoom")]
    public async Task JoinTeamDirectRoomAsync(Guid teamId, Guid otherTeamId)
    {
        var userId = RequireUserId();
        if (!await IsDirectCaptainAsync(teamId, otherTeamId, userId))
        {
            throw new HubException("Forbidden: Only team captains can join this chat.");
        }

        var roomId = await FindDirectRoomIdAsync(teamId, otherTeamId);
        if (!roomId.HasValue)
        {
            throw new HubException("Chat room not found. Open the chat first.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, RoomGroupName(roomId.Value));
        var roomPresence = _directPresenceByRoom.GetOrAdd(roomId.Value, static _ => new ConcurrentDictionary<string, DirectPresence>());
        var existing = roomPresence.Values
            .Where(p => p.UserId != userId)
            .GroupBy(p => (p.UserId, p.TeamId))
            .Select(g => new ChatPresenceNotification(roomId.Value, g.Key.UserId, g.Key.TeamId, true))
            .ToList();
        if (existing.Count > 0)
        {
            await Clients.Caller.ChatPresenceSnapshot(existing);
        }

        roomPresence[Context.ConnectionId] = new DirectPresence(userId, teamId);
        _roomsByConnection.GetOrAdd(Context.ConnectionId, static _ => new ConcurrentDictionary<Guid, byte>())[roomId.Value] = 0;
        await Clients.GroupExcept(RoomGroupName(roomId.Value), Context.ConnectionId)
            .ChatPresenceChanged(new ChatPresenceNotification(roomId.Value, userId, teamId, true));
    }

    [HubMethodName("LeaveTeamDirectRoom")]
    public async Task LeaveTeamDirectRoomAsync(Guid teamId, Guid otherTeamId)
    {
        var roomId = await FindDirectRoomIdAsync(teamId, otherTeamId);
        if (roomId.HasValue)
        {
            await RemoveDirectPresenceAsync(roomId.Value);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, RoomGroupName(roomId.Value));
        }
    }

    private async Task RemoveDirectPresenceAsync(Guid roomId)
    {
        if (!_directPresenceByRoom.TryGetValue(roomId, out var roomPresence)
            || !roomPresence.TryRemove(Context.ConnectionId, out var presence))
        {
            return;
        }

        if (roomPresence.IsEmpty)
        {
            _directPresenceByRoom.TryRemove(roomId, out _);
        }

        var stillOnline = roomPresence.Values.Any(p => p.UserId == presence.UserId && p.TeamId == presence.TeamId);
        if (!stillOnline)
        {
            await Clients.Group(RoomGroupName(roomId))
                .ChatPresenceChanged(new ChatPresenceNotification(roomId, presence.UserId, presence.TeamId, false));
        }

        if (_roomsByConnection.TryGetValue(Context.ConnectionId, out var rooms))
        {
            rooms.TryRemove(roomId, out _);
            if (rooms.IsEmpty)
            {
                _roomsByConnection.TryRemove(Context.ConnectionId, out _);
            }
        }
    }

    [HubMethodName("SendGlobalTyping")]
    public async Task SendGlobalTypingAsync(bool isTyping)
    {
        var userId = RequireUserId();
        var roomId = await _dbContext.ChatRooms.AsNoTracking()
            .Where(room => room.Type == ChatRoomType.Global)
            .Select(room => (Guid?)room.Id)
            .FirstOrDefaultAsync(Context.ConnectionAborted);
        if (!roomId.HasValue)
        {
            return;
        }

        await BroadcastTypingAsync(roomId.Value, null, true, userId, isTyping);
    }

    [HubMethodName("SendTeamTyping")]
    public async Task SendTeamTypingAsync(Guid teamId, bool isTyping)
    {
        var userId = RequireUserId();
        if (teamId == Guid.Empty || !await _membershipChecker.IsActiveMemberAsync(teamId, userId, Context.ConnectionAborted))
        {
            throw new HubException("Forbidden: You are not an active team member.");
        }

        var roomId = await _dbContext.ChatRooms.AsNoTracking()
            .Where(room => room.Type == ChatRoomType.Team && room.TeamId == teamId)
            .Select(room => (Guid?)room.Id)
            .FirstOrDefaultAsync(Context.ConnectionAborted);
        if (roomId.HasValue)
        {
            await BroadcastTypingAsync(roomId.Value, teamId, false, userId, isTyping);
        }
    }

    [HubMethodName("SendTeamDirectTyping")]
    public async Task SendTeamDirectTypingAsync(Guid teamId, Guid otherTeamId, bool isTyping)
    {
        var userId = RequireUserId();
        if (!await IsDirectCaptainAsync(teamId, otherTeamId, userId))
        {
            throw new HubException("Forbidden: Only team captains can use this chat.");
        }

        var roomId = await FindDirectRoomIdAsync(teamId, otherTeamId);
        if (roomId.HasValue)
        {
            await BroadcastTypingAsync(roomId.Value, teamId, false, userId, isTyping);
        }
    }

    private async Task<Guid?> FindDirectRoomIdAsync(Guid teamId, Guid otherTeamId)
    {
        var first = teamId.CompareTo(otherTeamId) < 0 ? teamId : otherTeamId;
        var second = teamId.CompareTo(otherTeamId) < 0 ? otherTeamId : teamId;
        return await _dbContext.ChatRooms.AsNoTracking()
            .Where(room => room.Type == ChatRoomType.TeamDirect
                && room.TeamId == first
                && room.OtherTeamId == second)
            .Select(room => (Guid?)room.Id)
            .FirstOrDefaultAsync(Context.ConnectionAborted);
    }

    private async Task<bool> IsDirectCaptainAsync(Guid teamId, Guid otherTeamId, Guid userId)
    {
        return teamId != Guid.Empty && otherTeamId != Guid.Empty && teamId != otherTeamId
            && (await _captaincyChecker.IsCaptainOrViceCaptainAsync(teamId, userId, Context.ConnectionAborted)
                || await _captaincyChecker.IsCaptainOrViceCaptainAsync(otherTeamId, userId, Context.ConnectionAborted));
    }

    private async Task BroadcastTypingAsync(Guid roomId, Guid? teamId, bool isGlobal, Guid userId, bool isTyping)
    {
        var names = await _accounts.GetFullNamesAsync([userId], Context.ConnectionAborted);
        await _broadcaster.BroadcastTypingAsync(new ChatRealtimeTyping(
            roomId, isGlobal, teamId, userId, names.GetValueOrDefault(userId, "لاعب"), isTyping), Context.ConnectionAborted);
    }

    public const string GlobalGroupName = "chat:global";

    public static string RoomGroupName(Guid roomId) => $"chat:room:{roomId:D}";
    public static string UserGroupName(Guid userId) => $"chat:user:{userId:D}";

    private Guid RequireUserId() => Context.User?.GetUserId()
        ?? throw new HubException("Unauthorized: Valid user session required.");
}
