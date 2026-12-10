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
    string Body,
    DateTime CreatedAtUtc,
    bool IsGlobal,
    Guid? TeamId,
    Guid? ReplyToMessageId,
    IReadOnlyList<ChatMentionDto> Mentions);

public sealed record ChatMessageDeletedNotification(
    Guid RoomId,
    Guid MessageId,
    Guid ActorUserId);

public sealed record ChatUserBannedNotification(Guid UserId, Guid? RoomId);

public interface IChatHubClient
{
    Task ChatMessageCreated(ChatMessageCreatedNotification notification);
    Task ChatMessageDeleted(ChatMessageDeletedNotification notification);
    Task ChatUserBanned(ChatUserBannedNotification notification);
}

[Authorize(AuthenticationSchemes = RealtimeAuthenticationExtensions.WsTicketScheme)]
public sealed class ChatHub : Hub<IChatHubClient>
{
    private readonly CommunityDbContext _dbContext;
    private readonly ITeamMembershipChecker _membershipChecker;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(
        CommunityDbContext dbContext,
        ITeamMembershipChecker membershipChecker,
        ILogger<ChatHub> logger)
    {
        _dbContext = dbContext;
        _membershipChecker = membershipChecker;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = RequireUserId();
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroupName(userId));
        await base.OnConnectedAsync();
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

    public const string GlobalGroupName = "chat:global";

    public static string RoomGroupName(Guid roomId) => $"chat:room:{roomId:D}";
    public static string UserGroupName(Guid userId) => $"chat:user:{userId:D}";

    private Guid RequireUserId() => Context.User?.GetUserId()
        ?? throw new HubException("Unauthorized: Valid user session required.");
}
