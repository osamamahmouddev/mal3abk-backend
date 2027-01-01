using Malabak.Modules.Community.Application;
using Malabak.Modules.Community.Application.Common;
using Malabak.Modules.Community.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Community.Infrastructure.Services;

public sealed class ChatService
{
    private static readonly string[] _allowedReactions = ["👍", "❤️", "😂", "😮", "😢", "🙏"];
    private readonly CommunityDbContext _dbContext;
    private readonly ITeamMembershipChecker _membershipChecker;
    private readonly ITeamCaptaincyChecker _captaincyChecker;
    private readonly IUserAccountsContract _accounts;
    private readonly IClock _clock;
    private readonly IAuditLog _audit;
    private readonly IChatRealtimeBroadcaster _realtime;
    private readonly INotificationPublisher _notifications;

    public ChatService(
        CommunityDbContext dbContext,
        ITeamMembershipChecker membershipChecker,
        ITeamCaptaincyChecker captaincyChecker,
        IUserAccountsContract accounts,
        IClock clock,
        IAuditLog audit,
        IChatRealtimeBroadcaster realtime,
        INotificationPublisher notifications)
    {
        _dbContext = dbContext;
        _membershipChecker = membershipChecker;
        _captaincyChecker = captaincyChecker;
        _accounts = accounts;
        _clock = clock;
        _audit = audit;
        _realtime = realtime;
        _notifications = notifications;
    }

    public async Task<Result<ChatMessagePageDto>> GetGlobalMessagesAsync(
        Guid playerId,
        DateTime? beforeUtc,
        Guid? beforeId,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var room = await GetOrCreateGlobalRoomAsync(cancellationToken);
        if (await IsBannedAsync(playerId, room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessagePageDto>(ChatErrors.MessageRejected);
        }
        return await ReadMessagesAsync(room.Id, playerId, beforeUtc, beforeId, pageSize, cancellationToken);
    }

    public async Task<GlobalChatPermissionsDto> GetGlobalPermissionsAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var verifiedIds = await _accounts.GetVerifiedMalabakMemberIdsAsync([playerId], cancellationToken);
        return new GlobalChatPermissionsDto(verifiedIds.Contains(playerId));
    }

    public async Task<Result<ChatMessagePageDto>> GetTeamMessagesAsync(
        Guid teamId,
        Guid playerId,
        DateTime? beforeUtc,
        Guid? beforeId,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var access = await EnsureTeamMemberAsync(teamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessagePageDto>(access.Error);
        }

        var room = await GetOrCreateTeamRoomAsync(teamId, cancellationToken);
        if (await IsBannedAsync(playerId, room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessagePageDto>(ChatErrors.MessageRejected);
        }
        return await ReadMessagesAsync(room.Id, playerId, beforeUtc, beforeId, pageSize, cancellationToken);
    }

    public async Task<Result<ChatDirectRoomDto>> GetTeamDirectRoomAsync(
        Guid teamId,
        Guid otherTeamId,
        Guid playerId,
        CancellationToken cancellationToken)
    {
        var access = await EnsureDirectTeamCaptainAsync(teamId, otherTeamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatDirectRoomDto>(access.Error);
        }

        var room = await GetOrCreateTeamDirectRoomAsync(teamId, otherTeamId, cancellationToken);
        var teamName = await _captaincyChecker.GetTeamNameAsync(teamId, cancellationToken) ?? "فريق";
        var otherTeamName = await _captaincyChecker.GetTeamNameAsync(otherTeamId, cancellationToken) ?? "فريق";
        return Result.Success(new ChatDirectRoomDto(room.Id, teamId, teamName, otherTeamId, otherTeamName));
    }

    public async Task<Result<ChatMessagePageDto>> GetTeamDirectMessagesAsync(
        Guid teamId,
        Guid otherTeamId,
        Guid playerId,
        DateTime? beforeUtc,
        Guid? beforeId,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var access = await EnsureDirectTeamCaptainAsync(teamId, otherTeamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessagePageDto>(access.Error);
        }

        var room = await GetOrCreateTeamDirectRoomAsync(teamId, otherTeamId, cancellationToken);
        if (await IsBannedAsync(playerId, room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessagePageDto>(ChatErrors.MessageRejected);
        }

        return await ReadMessagesAsync(room.Id, playerId, beforeUtc, beforeId, pageSize, cancellationToken);
    }

    public async Task<Result<ChatMessageReactionsDto>> SetReactionAsync(Guid messageId, Guid playerId, string reaction, CancellationToken cancellationToken)
    {
        if (!_allowedReactions.Contains(reaction, StringComparer.Ordinal))
        {
            return Result.Failure<ChatMessageReactionsDto>(ChatErrors.MessageRejected);
        }

        var access = await GetMessageAccessAsync(messageId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessageReactionsDto>(access.Error);
        }

        var existing = await _dbContext.ChatMessageReactions.FirstOrDefaultAsync(
            item => item.MessageId == messageId && item.UserId == playerId, cancellationToken);
        if (existing is null)
        {
            _dbContext.ChatMessageReactions.Add(ChatMessageReaction.Create(Guid.NewGuid(), messageId, playerId, reaction, _clock.UtcNow));
        }
        else
        {
            existing.Change(reaction, _clock.UtcNow);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await SaveAndBroadcastReactionsAsync(access.Value, messageId, playerId, reaction, cancellationToken);
    }

    public async Task<Result<ChatMessageReactionsDto>> ClearReactionAsync(Guid messageId, Guid playerId, CancellationToken cancellationToken)
    {
        var access = await GetMessageAccessAsync(messageId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessageReactionsDto>(access.Error);
        }

        var existing = await _dbContext.ChatMessageReactions.FirstOrDefaultAsync(
            item => item.MessageId == messageId && item.UserId == playerId, cancellationToken);
        if (existing is not null)
        {
            _dbContext.ChatMessageReactions.Remove(existing);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return await SaveAndBroadcastReactionsAsync(access.Value, messageId, playerId, null, cancellationToken);
    }

    public async Task<Result> MarkGlobalReadAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var room = await GetOrCreateGlobalRoomAsync(cancellationToken);
        await MarkReadAsync(room, playerId, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> MarkTeamReadAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken)
    {
        var access = await EnsureTeamMemberAsync(teamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return access;
        }

        var room = await GetOrCreateTeamRoomAsync(teamId, cancellationToken);
        await MarkReadAsync(room, playerId, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> MarkTeamDirectReadAsync(
        Guid teamId,
        Guid otherTeamId,
        Guid playerId,
        CancellationToken cancellationToken)
    {
        var access = await EnsureDirectTeamCaptainAsync(teamId, otherTeamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return access;
        }

        var room = await GetOrCreateTeamDirectRoomAsync(teamId, otherTeamId, cancellationToken);
        await MarkReadAsync(room, playerId, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<ChatMessageReadersDto>> GetMessageReadersAsync(
        Guid messageId,
        Guid playerId,
        CancellationToken cancellationToken)
    {
        var access = await GetMessageAccessAsync(messageId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessageReadersDto>(access.Error);
        }

        var msg = access.Value.Message;
        var readerRows = await _dbContext.ChatRoomReadStates.AsNoTracking()
            .Where(r => r.RoomId == msg.RoomId && r.UserId != msg.SenderUserId && r.LastReadAtUtc >= msg.CreatedAtUtc)
            .OrderByDescending(r => r.LastReadAtUtc)
            .Take(100)
            .Select(r => new { r.UserId, r.LastReadAtUtc })
            .ToListAsync(cancellationToken);

        var names = readerRows.Count == 0
            ? new Dictionary<Guid, string>()
            : await _accounts.GetFullNamesAsync(readerRows.Select(r => r.UserId).Distinct().ToArray(), cancellationToken);

        var readers = readerRows
            .Select(r => new ChatMessageReaderDto(
                r.UserId,
                names.GetValueOrDefault(r.UserId) ?? "لاعب",
                r.LastReadAtUtc))
            .ToList();

        return Result.Success(new ChatMessageReadersDto(messageId, readers.Count, readers));
    }

    public async Task<Result<ChatUnreadSummaryDto>> GetUnreadSummaryAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var teamIds = await _membershipChecker.GetActiveTeamIdsAsync(playerId, cancellationToken);
        var captainTeamIds = new HashSet<Guid>();
        foreach (var teamId in teamIds)
        {
            if (await _captaincyChecker.IsCaptainOrViceCaptainAsync(teamId, playerId, cancellationToken))
            {
                captainTeamIds.Add(teamId);
            }
        }

        var rooms = await _dbContext.ChatRooms.AsNoTracking()
            .Where(room => room.Type == ChatRoomType.Global
                || (room.Type == ChatRoomType.Team && room.TeamId.HasValue && teamIds.Contains(room.TeamId.Value))
                || (room.Type == ChatRoomType.TeamDirect && room.TeamId.HasValue && room.OtherTeamId.HasValue
                    && (captainTeamIds.Contains(room.TeamId.Value) || captainTeamIds.Contains(room.OtherTeamId.Value))))
            .Select(room => new { room.Id, room.TeamId, room.OtherTeamId, IsGlobal = room.Type == ChatRoomType.Global })
            .ToListAsync(cancellationToken);
        var roomIds = rooms.Select(room => room.Id).ToArray();
        var readStates = await _dbContext.ChatRoomReadStates.AsNoTracking()
            .Where(state => state.UserId == playerId && roomIds.Contains(state.RoomId))
            .ToDictionaryAsync(state => state.RoomId, state => state.LastReadAtUtc, cancellationToken);
        var messages = await _dbContext.ChatMessages.AsNoTracking()
            .Where(message => roomIds.Contains(message.RoomId) && message.Status == ChatMessageStatus.Active)
            .Select(message => new { message.Id, message.RoomId, message.SenderUserId, message.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        var mentionRows = await _dbContext.ChatMessageMentions.AsNoTracking()
            .Where(mention => messages.Select(message => message.Id).Contains(mention.MessageId))
            .Select(mention => new { mention.MessageId, mention.TargetId, mention.Type })
            .ToListAsync(cancellationToken);
        var unread = rooms.Select(room =>
        {
            var cutoff = readStates.GetValueOrDefault(room.Id, DateTime.MinValue);
            var roomMessages = messages.Where(message => message.RoomId == room.Id && message.CreatedAtUtc > cutoff && message.SenderUserId != playerId).ToList();
            var mentionIds = roomMessages.Select(message => message.Id).ToHashSet();
            var mentionCount = mentionRows.Count(mention => mentionIds.Contains(mention.MessageId)
                && ((mention.Type == ChatMentionType.User && mention.TargetId == playerId)
                    || (mention.Type == ChatMentionType.Team && teamIds.Contains(mention.TargetId))));
            return new ChatUnreadRoomDto(room.Id, room.TeamId, room.IsGlobal, roomMessages.Count, mentionCount, room.OtherTeamId);
        }).Where(room => room.UnreadCount > 0 || room.MentionCount > 0).ToArray();
        return Result.Success(new ChatUnreadSummaryDto(unread.Sum(room => room.UnreadCount), unread.Sum(room => room.MentionCount), unread));
    }

    public async Task<Result<ChatMessageDto>> SendGlobalMessageAsync(
        Guid playerId,
        SendChatMessageRequest request,
        CancellationToken cancellationToken)
    {
        var room = await GetOrCreateGlobalRoomAsync(cancellationToken);
        if (await IsBannedAsync(playerId, room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessageDto>(ChatErrors.MessageRejected);
        }
        return await SendAsync(room, playerId, request, cancellationToken);
    }

    public async Task<Result<ChatMessageDto>> SendTeamMessageAsync(
        Guid teamId,
        Guid playerId,
        SendChatMessageRequest request,
        CancellationToken cancellationToken)
    {
        var access = await EnsureTeamMemberAsync(teamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessageDto>(access.Error);
        }

        var room = await GetOrCreateTeamRoomAsync(teamId, cancellationToken);
        if (await IsBannedAsync(playerId, room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessageDto>(ChatErrors.MessageRejected);
        }
        return await SendAsync(room, playerId, request, cancellationToken);
    }

    public async Task<Result<ChatMessageDto>> SendTeamDirectMessageAsync(
        Guid teamId,
        Guid otherTeamId,
        Guid playerId,
        SendChatMessageRequest request,
        CancellationToken cancellationToken)
    {
        var access = await EnsureDirectTeamCaptainAsync(teamId, otherTeamId, playerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ChatMessageDto>(access.Error);
        }

        var room = await GetOrCreateTeamDirectRoomAsync(teamId, otherTeamId, cancellationToken);
        if (await IsBannedAsync(playerId, room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessageDto>(ChatErrors.MessageRejected);
        }

        return await SendAsync(room, playerId, request, cancellationToken);
    }

    public async Task<Result<ChatMuteDto>> GetTeamMuteAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken)
    {
        var access = await EnsureTeamMemberAsync(teamId, playerId, cancellationToken);
        if (access.IsFailure) return Result.Failure<ChatMuteDto>(access.Error);
        var room = await GetOrCreateTeamRoomAsync(teamId, cancellationToken);
        return await GetMuteAsync(room.Id, playerId, cancellationToken);
    }

    public async Task<Result<ChatMuteDto>> GetGlobalMuteAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var room = await GetOrCreateGlobalRoomAsync(cancellationToken);
        return await GetMuteAsync(room.Id, playerId, cancellationToken);
    }

    public async Task<Result<ChatMuteDto>> SetGlobalMuteAsync(Guid playerId, DateTime? mutedUntilUtc, CancellationToken cancellationToken)
    {
        var room = await GetOrCreateGlobalRoomAsync(cancellationToken);
        return await SetMuteAsync(room.Id, playerId, mutedUntilUtc, cancellationToken);
    }

    public async Task<Result> ClearGlobalMuteAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var room = await GetOrCreateGlobalRoomAsync(cancellationToken);
        return await ClearMuteAsync(room.Id, playerId, cancellationToken);
    }

    public async Task<Result<ChatMuteDto>> SetTeamMuteAsync(Guid teamId, Guid playerId, DateTime? mutedUntilUtc, CancellationToken cancellationToken)
    {
        var access = await EnsureTeamMemberAsync(teamId, playerId, cancellationToken);
        if (access.IsFailure) return Result.Failure<ChatMuteDto>(access.Error);
        var room = await GetOrCreateTeamRoomAsync(teamId, cancellationToken);
        return await SetMuteAsync(room.Id, playerId, mutedUntilUtc, cancellationToken);
    }

    public async Task<Result> ClearTeamMuteAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken)
    {
        var access = await EnsureTeamMemberAsync(teamId, playerId, cancellationToken);
        if (access.IsFailure) return access;
        var room = await GetOrCreateTeamRoomAsync(teamId, cancellationToken);
        return await ClearMuteAsync(room.Id, playerId, cancellationToken);
    }

    private async Task<Result<ChatMuteDto>> GetMuteAsync(Guid roomId, Guid playerId, CancellationToken cancellationToken)
    {
        var mute = await _dbContext.ChatMutes.AsNoTracking().FirstOrDefaultAsync(x => x.RoomId == roomId && x.UserId == playerId, cancellationToken);
        var isMuted = mute is not null && (!mute.MutedUntilUtc.HasValue || mute.MutedUntilUtc > _clock.UtcNow);
        return Result.Success(new ChatMuteDto(isMuted, isMuted ? mute!.MutedUntilUtc : null));
    }

    private async Task<Result<ChatMuteDto>> SetMuteAsync(Guid roomId, Guid playerId, DateTime? mutedUntilUtc, CancellationToken cancellationToken)
    {
        if (mutedUntilUtc.HasValue && mutedUntilUtc <= _clock.UtcNow) return Result.Failure<ChatMuteDto>(ChatErrors.MessageRejected);
        var mute = await _dbContext.ChatMutes.FirstOrDefaultAsync(x => x.RoomId == roomId && x.UserId == playerId, cancellationToken);
        if (mute is null)
        {
            mute = ChatMute.Create(Guid.NewGuid(), roomId, playerId, mutedUntilUtc, _clock.UtcNow);
            _dbContext.ChatMutes.Add(mute);
        }
        else
        {
            mute.Update(mutedUntilUtc);
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(new ChatMuteDto(mutedUntilUtc is null || mutedUntilUtc > _clock.UtcNow, mutedUntilUtc));
    }

    private async Task<Result> ClearMuteAsync(Guid roomId, Guid playerId, CancellationToken cancellationToken)
    {
        var mute = await _dbContext.ChatMutes.FirstOrDefaultAsync(x => x.RoomId == roomId && x.UserId == playerId, cancellationToken);
        if (mute is not null)
        {
            _dbContext.ChatMutes.Remove(mute);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        return Result.Success();
    }

    public async Task<Result> ReportMessageAsync(Guid messageId, Guid reporterUserId, string? reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return Result.Failure(ChatErrors.MessageRejected);
        }

        var message = await (
            from candidate in _dbContext.ChatMessages.AsNoTracking()
            join room in _dbContext.ChatRooms.AsNoTracking() on candidate.RoomId equals room.Id
            where candidate.Id == messageId
            select new { candidate.Id, room.Type, room.TeamId, room.OtherTeamId })
            .FirstOrDefaultAsync(cancellationToken);
        if (message is null)
        {
            return Result.Failure(ChatErrors.MessageNotFound);
        }

        if (message.Type == ChatRoomType.Team
            && (!message.TeamId.HasValue || !await _membershipChecker.IsActiveMemberAsync(message.TeamId.Value, reporterUserId, cancellationToken)))
        {
            return Result.Failure(ChatErrors.NotTeamMember);
        }

        if (message.Type == ChatRoomType.TeamDirect &&
            !await IsDirectTeamCaptainAsync(message.TeamId, message.OtherTeamId, reporterUserId, cancellationToken))
        {
            return Result.Failure(ChatErrors.NotCaptain);
        }

        var alreadyReported = await _dbContext.ChatReports.AnyAsync(
            report => report.MessageId == messageId && report.ReporterUserId == reporterUserId,
            cancellationToken);
        if (alreadyReported)
        {
            return Result.Failure(ChatErrors.DuplicateReport);
        }

        var report = ChatReport.Create(Guid.NewGuid(), messageId, reporterUserId, reason, _clock.UtcNow);
        _dbContext.ChatReports.Add(report);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry("chat.report.created", "ChatMessage", messageId.ToString("D"), reporterUserId, AuditActorType.User, Reason: reason), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<AdminChatMessagePageDto>> ListAdminMessagesAsync(
        Guid? roomId,
        Guid? teamId,
        bool? isGlobal,
        Guid? senderUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.ChatMessages.IgnoreQueryFilters().AsNoTracking().AsQueryable();
        if (roomId.HasValue)
        {
            query = query.Where(message => message.RoomId == roomId.Value);
        }

        if (teamId.HasValue)
        {
            var teamRoomIds = await _dbContext.ChatRooms.AsNoTracking()
                .Where(room =>
                    (room.Type == ChatRoomType.Team && room.TeamId == teamId.Value)
                    || (room.Type == ChatRoomType.TeamDirect
                        && (room.TeamId == teamId.Value || room.OtherTeamId == teamId.Value)))
                .Select(room => room.Id)
                .ToArrayAsync(cancellationToken);
            if (teamRoomIds.Length == 0)
            {
                return Result.Success(new AdminChatMessagePageDto([], 1, Math.Clamp(pageSize, 1, 100), 0));
            }
            query = query.Where(message => teamRoomIds.Contains(message.RoomId));
        }

        if (isGlobal.HasValue)
        {
            query = query.Where(message => _dbContext.ChatRooms.Any(room =>
                room.Id == message.RoomId && (isGlobal.Value
                    ? room.Type == ChatRoomType.Global
                    : room.Type == ChatRoomType.Team || room.Type == ChatRoomType.TeamDirect)));
        }

        if (senderUserId.HasValue)
        {
            query = query.Where(message => message.SenderUserId == senderUserId.Value);
        }

        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(message => message.CreatedAtUtc)
            .ThenByDescending(message => message.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(message => new AdminChatMessageDto(message.Id, message.RoomId, message.SenderUserId, message.Body, message.CreatedAtUtc, message.Status.ToString()))
            .ToListAsync(cancellationToken);

        var senderIds = items.Select(item => item.SenderUserId).Distinct().ToArray();
        var senderNames = senderIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await _accounts.GetFullNamesAsync(senderIds, cancellationToken);
        var roomIds = items.Select(item => item.RoomId).Distinct().ToArray();
        var rooms = await _dbContext.ChatRooms.AsNoTracking()
            .Where(room => roomIds.Contains(room.Id))
            .Select(room => new { room.Id, room.Type, room.TeamId, room.OtherTeamId })
            .ToDictionaryAsync(room => room.Id, cancellationToken);
        var teamIds = rooms.Values
            .Where(room => room.Type is ChatRoomType.Team or ChatRoomType.TeamDirect)
            .SelectMany(room => new[] { room.TeamId, room.OtherTeamId })
            .Where(teamId => teamId.HasValue)
            .Select(teamId => teamId!.Value)
            .Distinct()
            .ToArray();
        var teamNameById = new Dictionary<Guid, string>();
        foreach (var currentTeamId in teamIds)
        {
            var teamName = await _captaincyChecker.GetTeamNameAsync(currentTeamId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(teamName))
            {
                teamNameById[currentTeamId] = teamName;
            }
        }
        items = items.Select(item =>
        {
            var room = rooms.GetValueOrDefault(item.RoomId);
            var isRoomGlobal = room?.Type == ChatRoomType.Global;
            var teamName = room?.TeamId is { } teamId
                ? teamNameById.GetValueOrDefault(teamId)
                : null;
            var otherTeamName = room?.OtherTeamId is { } otherTeamId
                ? teamNameById.GetValueOrDefault(otherTeamId)
                : null;
            return item with
            {
                SenderName = senderNames.GetValueOrDefault(item.SenderUserId),
                IsGlobal = isRoomGlobal,
                TeamName = teamName,
                OtherTeamName = otherTeamName,
            };
        }).ToList();

        return Result.Success(new AdminChatMessagePageDto(items, safePage, safePageSize, total));
    }

    public async Task<Result> DeleteMessageAsAdminAsync(Guid messageId, Guid adminUserId, string? reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return Result.Failure(ChatErrors.MessageRejected);
        }

        var message = await _dbContext.ChatMessages.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        if (message is null)
        {
            return Result.Failure(ChatErrors.MessageNotFound);
        }

        if (!message.IsDeleted)
        {
            message.MarkDeleted(_clock.UtcNow);
            await _dbContext.SaveChangesAsync(cancellationToken);
            var isGlobal = await _dbContext.ChatRooms.AsNoTracking()
                .Where(room => room.Id == message.RoomId)
                .Select(room => room.Type == ChatRoomType.Global)
                .FirstOrDefaultAsync(cancellationToken);
            await _realtime.BroadcastMessageDeletedAsync(message.RoomId, isGlobal, message.Id, adminUserId, cancellationToken);
        }

        await _audit.RecordAsync(new AuditEntry("chat.message.deleted", "ChatMessage", messageId.ToString("D"), adminUserId, AuditActorType.Admin, Reason: reason), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<Guid>> BanUserAsync(AdminChatBanRequest request, Guid adminUserId, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty || string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
        {
            return Result.Failure<Guid>(ChatErrors.MessageRejected);
        }

        if (request.ExpiresAtUtc.HasValue && request.ExpiresAtUtc.Value <= _clock.UtcNow)
        {
            return Result.Failure<Guid>(ChatErrors.MessageRejected);
        }

        if (request.RoomId.HasValue && !await _dbContext.ChatRooms.AnyAsync(room => room.Id == request.RoomId.Value, cancellationToken))
        {
            return Result.Failure<Guid>(ChatErrors.RoomNotFound);
        }

        var ban = ChatBan.Create(Guid.NewGuid(), request.UserId, request.RoomId, request.Reason, request.ExpiresAtUtc, adminUserId, _clock.UtcNow);
        _dbContext.ChatBans.Add(ban);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _realtime.BroadcastUserBannedAsync(ban.RoomId, ban.UserId, cancellationToken);
        await _audit.RecordAsync(new AuditEntry("chat.user.banned", "ChatBan", ban.Id.ToString("D"), adminUserId, AuditActorType.Admin, After: new { request.UserId, request.RoomId, request.ExpiresAtUtc }, Reason: request.Reason), cancellationToken);
        return Result.Success(ban.Id);
    }

    public async Task<Result> UnbanUserAsync(Guid banId, Guid adminUserId, CancellationToken cancellationToken)
    {
        var ban = await _dbContext.ChatBans.FirstOrDefaultAsync(item => item.Id == banId, cancellationToken);
        if (ban is null)
        {
            return Result.Failure(ChatErrors.BanNotFound);
        }

        ban.SoftDelete(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry("chat.user.unbanned", "ChatBan", banId.ToString("D"), adminUserId, AuditActorType.Admin), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<AdminChatBanPageDto>> ListAdminBansAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        var query = _dbContext.ChatBans.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(ban => ban.CreatedAtUtc)
            .ThenByDescending(ban => ban.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(ban => new AdminChatBanDto(
                ban.Id,
                ban.UserId,
                ban.RoomId,
                ban.Reason,
                ban.ExpiresAtUtc,
                ban.CreatedByUserId,
                ban.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Result.Success(new AdminChatBanPageDto(items, safePage, safePageSize, total));
    }

    public async Task<Result<AdminChatReportPageDto>> ListAdminReportsAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        var query = _dbContext.ChatReports.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var reports = await query.OrderBy(report => report.Status).ThenByDescending(report => report.CreatedAtUtc)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);
        var messageIds = reports.Select(report => report.MessageId).ToArray();
        var messages = await _dbContext.ChatMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(message => messageIds.Contains(message.Id))
            .ToDictionaryAsync(message => message.Id, cancellationToken);

        var items = reports.Select(report => new AdminChatReportDto(
            report.Id,
            report.MessageId,
            report.ReporterUserId,
            report.Reason,
            report.Status.ToString(),
            report.CreatedAtUtc,
            report.ReviewedByUserId,
            report.ReviewedAtUtc,
            messages.TryGetValue(report.MessageId, out var message)
                ? new AdminChatMessageDto(message.Id, message.RoomId, message.SenderUserId, message.Body, message.CreatedAtUtc, message.Status.ToString())
                : null)).ToList();

        return Result.Success(new AdminChatReportPageDto(items, safePage, safePageSize, total));
    }

    public async Task<Result> ReviewReportAsync(Guid reportId, string? status, Guid adminUserId, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ChatReportStatus>(status, true, out var parsedStatus) || parsedStatus == ChatReportStatus.Open)
        {
            return Result.Failure(ChatErrors.InvalidReportStatus);
        }

        var report = await _dbContext.ChatReports.FirstOrDefaultAsync(item => item.Id == reportId, cancellationToken);
        if (report is null)
        {
            return Result.Failure(ChatErrors.ReportNotFound);
        }

        report.Review(parsedStatus, adminUserId, _clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry("chat.report.reviewed", "ChatReport", reportId.ToString("D"), adminUserId, AuditActorType.Admin, After: new { Status = parsedStatus.ToString() }), cancellationToken);
        return Result.Success();
    }

    public async Task<Result> DeleteTeamMessageAsync(
        Guid teamId,
        Guid playerId,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        if (await _captaincyChecker.GetCaptainPlayerIdAsync(teamId, cancellationToken) != playerId)
        {
            return Result.Failure(ChatErrors.NotCaptain);
        }

        var room = await _dbContext.ChatRooms.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Type == ChatRoomType.Team && r.TeamId == teamId, cancellationToken);
        if (room is null)
        {
            return Result.Failure(ChatErrors.RoomNotFound);
        }

        var message = await _dbContext.ChatMessages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.RoomId == room.Id, cancellationToken);
        if (message is null)
        {
            return Result.Failure(ChatErrors.MessageNotFound);
        }

        message.MarkDeleted(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _realtime.BroadcastMessageDeletedAsync(message.RoomId, false, message.Id, playerId, cancellationToken);
        return Result.Success();
    }

    private async Task<Result<ChatMessagePageDto>> ReadMessagesAsync(
        Guid roomId,
        Guid playerId,
        DateTime? beforeUtc,
        Guid? beforeId,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var safePageSize = Math.Clamp(pageSize, 1, 50);
        var query = _dbContext.ChatMessages.AsNoTracking()
            .Where(m => m.RoomId == roomId && m.Status == ChatMessageStatus.Active);

        if (beforeUtc.HasValue && beforeId.HasValue)
        {
            query = query.Where(m => m.CreatedAtUtc < beforeUtc.Value
                || (m.CreatedAtUtc == beforeUtc.Value && m.Id.CompareTo(beforeId.Value) < 0));
        }

        var items = await query
            .OrderByDescending(m => m.CreatedAtUtc)
            .ThenByDescending(m => m.Id)
            .Take(safePageSize + 1)
            .Select(m => new ChatMessageDto(m.Id, m.RoomId, m.SenderUserId, m.Body, m.CreatedAtUtc, false, m.ReplyToMessageId, _dbContext.ChatMessageMentions.Where(x => x.MessageId == m.Id).Select(x => new ChatMentionDto(x.TargetId, x.Type.ToString())).ToList()))
            .ToListAsync(cancellationToken);

        var senderNames = await _accounts.GetFullNamesAsync(
            items.Select(item => item.SenderUserId).Distinct().ToArray(),
            cancellationToken);
        var verifiedSenderIds = await _accounts.GetVerifiedMalabakMemberIdsAsync(
            items.Select(item => item.SenderUserId).Distinct().ToArray(), cancellationToken);
        items = items.Select(item => item with
        {
            SenderName = senderNames.GetValueOrDefault(item.SenderUserId),
            IsMine = item.SenderUserId == playerId,
            SenderIsMalabakMemberVerified = verifiedSenderIds.Contains(item.SenderUserId)
        }).ToList();

        var reactionRows = await _dbContext.ChatMessageReactions.AsNoTracking()
            .Where(reaction => items.Select(item => item.Id).Contains(reaction.MessageId))
            .Select(reaction => new { reaction.MessageId, reaction.UserId, reaction.Reaction })
            .ToListAsync(cancellationToken);
        var readStates = await _dbContext.ChatRoomReadStates.AsNoTracking()
            .Where(state => state.RoomId == roomId && state.UserId != playerId)
            .Select(state => new { state.UserId, state.LastReadAtUtc })
            .ToListAsync(cancellationToken);
        items = items.Select(item => item with
        {
            Reactions = reactionRows.Where(reaction => reaction.MessageId == item.Id)
                .GroupBy(reaction => reaction.Reaction)
                .Select(group => new ChatReactionCountDto(group.Key, group.Count(), group.Any(item => item.UserId == playerId)))
                .ToArray(),
            SeenCount = item.IsMine
                ? readStates.Count(state => state.UserId != item.SenderUserId && state.LastReadAtUtc >= item.CreatedAtUtc)
                : 0
        }).ToList();

        var hasMore = items.Count > safePageSize;
        if (hasMore)
        {
            items.RemoveAt(items.Count - 1);
        }

        return Result.Success(new ChatMessagePageDto(
            items,
            hasMore ? items[^1].CreatedAtUtc : null,
            hasMore ? items[^1].Id : null));
    }

    private async Task<Result<ChatMessageAccess>> GetMessageAccessAsync(Guid messageId, Guid playerId, CancellationToken cancellationToken)
    {
        var access = await _dbContext.ChatMessages.AsNoTracking()
            .Join(_dbContext.ChatRooms.AsNoTracking(), message => message.RoomId, room => room.Id, (message, room) => new { message, room })
            .FirstOrDefaultAsync(item => item.message.Id == messageId && item.message.Status == ChatMessageStatus.Active, cancellationToken);
        if (access is null)
        {
            return Result.Failure<ChatMessageAccess>(ChatErrors.MessageNotFound);
        }

        if (access.room.Type == ChatRoomType.Team && access.room.TeamId.HasValue
            && !await _membershipChecker.IsActiveMemberAsync(access.room.TeamId.Value, playerId, cancellationToken))
        {
            return Result.Failure<ChatMessageAccess>(ChatErrors.NotTeamMember);
        }

        if (access.room.Type == ChatRoomType.TeamDirect &&
            !await IsDirectTeamCaptainAsync(access.room.TeamId, access.room.OtherTeamId, playerId, cancellationToken))
        {
            return Result.Failure<ChatMessageAccess>(ChatErrors.NotCaptain);
        }

        if (await IsBannedAsync(playerId, access.room.Id, cancellationToken))
        {
            return Result.Failure<ChatMessageAccess>(ChatErrors.MessageRejected);
        }

        return Result.Success(new ChatMessageAccess(access.message, access.room));
    }

    private async Task<Result<ChatMessageReactionsDto>> SaveAndBroadcastReactionsAsync(
        ChatMessageAccess access,
        Guid messageId,
        Guid playerId,
        string? reaction,
        CancellationToken cancellationToken)
    {
        var items = await _dbContext.ChatMessageReactions.AsNoTracking()
            .Where(item => item.MessageId == messageId)
            .GroupBy(item => item.Reaction)
            .Select(group => new ChatReactionCountDto(
                group.Key,
                group.Count(),
                group.Any(item => item.UserId == playerId)))
            .ToListAsync(cancellationToken);
        var result = new ChatMessageReactionsDto(messageId, items);
        await _realtime.BroadcastReactionAsync(new ChatRealtimeReaction(
            messageId,
            access.Message.RoomId,
            access.Room.Type == ChatRoomType.Global,
            playerId,
            reaction,
            items,
            access.Room.TeamId), cancellationToken);
        return Result.Success(result);
    }

    private async Task MarkReadAsync(ChatRoom room, Guid playerId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var state = await _dbContext.ChatRoomReadStates.FirstOrDefaultAsync(
            item => item.RoomId == room.Id && item.UserId == playerId, cancellationToken);
        if (state is null)
        {
            _dbContext.ChatRoomReadStates.Add(ChatRoomReadState.Create(Guid.NewGuid(), room.Id, playerId, now));
        }
        else
        {
            state.MarkRead(now);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _realtime.BroadcastRoomReadAsync(
            new ChatRealtimeRoomRead(room.Id, room.Type == ChatRoomType.Global, room.TeamId, playerId, now),
            cancellationToken);
    }

    private sealed record ChatMessageAccess(ChatMessage Message, ChatRoom Room);

    private async Task<Result<ChatMessageDto>> SendAsync(
        ChatRoom room,
        Guid playerId,
        SendChatMessageRequest request,
        CancellationToken cancellationToken)
    {
        var normalized = ChatModerationService.ValidateAndNormalize(request.Body);
        if (normalized.IsFailure)
        {
            return Result.Failure<ChatMessageDto>(normalized.Error);
        }

        if (ChatLinkDetector.ContainsLink(normalized.Value))
        {
            var isVerifiedMember = room.Type == ChatRoomType.Global
                && (await _accounts.GetVerifiedMalabakMemberIdsAsync([playerId], cancellationToken)).Contains(playerId);
            var linkPolicyError = ChatLinkPolicy.Validate(room.Type == ChatRoomType.Global, isVerifiedMember, normalized.Value);
            if (linkPolicyError is not null)
            {
                return Result.Failure<ChatMessageDto>(linkPolicyError);
            }
        }

        if (request.ReplyToMessageId.HasValue && !await _dbContext.ChatMessages.AnyAsync(x => x.Id == request.ReplyToMessageId && x.RoomId == room.Id && x.Status == ChatMessageStatus.Active, cancellationToken))
        {
            return Result.Failure<ChatMessageDto>(ChatErrors.MessageNotFound);
        }

        var userIds = (request.MentionedUserIds ?? []).Where(x => x != Guid.Empty).Distinct().Take(20).ToArray();
        var teamIds = (request.MentionedTeamIds ?? []).Where(x => x != Guid.Empty).Distinct().Take(10).ToArray();
        if (room.Type == ChatRoomType.Team && room.TeamId.HasValue)
        {
            var memberIds = (await _membershipChecker.GetActiveMemberPlayerIdsAsync(room.TeamId.Value, cancellationToken)).ToHashSet();
            var mentionedTeams = new List<IReadOnlyList<Guid>>();
            foreach (var teamId in teamIds)
                mentionedTeams.Add(await _membershipChecker.GetActiveMemberPlayerIdsAsync(teamId, cancellationToken));
            if (userIds.Any(id => !memberIds.Contains(id))
                || teamIds.Any(id => id != room.TeamId.Value)
                || mentionedTeams.Any(members => members.Count == 0))
            {
                return Result.Failure<ChatMessageDto>(ChatErrors.MessageRejected);
            }
        }
        else if (room.Type == ChatRoomType.TeamDirect)
        {
            if (!await IsDirectTeamCaptainAsync(room.TeamId, room.OtherTeamId, playerId, cancellationToken))
            {
                return Result.Failure<ChatMessageDto>(ChatErrors.NotCaptain);
            }

            // Direct team chat is limited to its two captaincy groups. Do not let a
            // crafted API request notify arbitrary users or teams outside this room.
            if (userIds.Length > 0 || teamIds.Length > 0)
            {
                return Result.Failure<ChatMessageDto>(ChatErrors.MessageRejected);
            }
        }

        var message = ChatMessage.Create(Guid.NewGuid(), room.Id, playerId, normalized.Value, _clock.UtcNow, request.ReplyToMessageId);
        _dbContext.ChatMessages.Add(message);
        foreach (var id in userIds) _dbContext.ChatMessageMentions.Add(ChatMessageMention.Create(Guid.NewGuid(), message.Id, id, ChatMentionType.User));
        foreach (var id in teamIds) _dbContext.ChatMessageMentions.Add(ChatMessageMention.Create(Guid.NewGuid(), message.Id, id, ChatMentionType.Team));
        await _dbContext.SaveChangesAsync(cancellationToken);

        await PublishChatNotificationsAsync(room, message, userIds, teamIds, cancellationToken);

        var senderName = (await _accounts.GetFullNamesAsync([message.SenderUserId], cancellationToken))
            .GetValueOrDefault(message.SenderUserId);
        var senderIsVerified = (await _accounts.GetVerifiedMalabakMemberIdsAsync([message.SenderUserId], cancellationToken))
            .Contains(message.SenderUserId);

        await _realtime.BroadcastMessageCreatedAsync(new ChatRealtimeMessage(
            message.Id,
            message.RoomId,
            room.Type == ChatRoomType.Global,
            message.SenderUserId,
            senderName,
            false,
            message.Body,
            message.CreatedAtUtc,
            room.TeamId,
            message.ReplyToMessageId,
            userIds.Select(id => new ChatMentionDto(id, nameof(ChatMentionType.User)))
                .Concat(teamIds.Select(id => new ChatMentionDto(id, nameof(ChatMentionType.Team))))
                .ToArray(),
            senderIsVerified), cancellationToken);

        return Result.Success(new ChatMessageDto(message.Id, message.RoomId, message.SenderUserId, message.Body, message.CreatedAtUtc, false, message.ReplyToMessageId,
            userIds.Select(id => new ChatMentionDto(id, nameof(ChatMentionType.User))).Concat(teamIds.Select(id => new ChatMentionDto(id, nameof(ChatMentionType.Team))).ToArray()).ToArray(),
            SenderName: senderName,
            IsMine: true,
            SenderIsMalabakMemberVerified: senderIsVerified));
    }

    private async Task PublishChatNotificationsAsync(ChatRoom room, ChatMessage message, IReadOnlyCollection<Guid> userIds, IReadOnlyCollection<Guid> teamIds, CancellationToken cancellationToken)
    {
        var recipients = new HashSet<Guid>(userIds.Where(id => id != message.SenderUserId));
        if (room.Type == ChatRoomType.TeamDirect && room.TeamId.HasValue && room.OtherTeamId.HasValue)
        {
            foreach (var teamId in new[] { room.TeamId.Value, room.OtherTeamId.Value })
            {
                var captainId = await _captaincyChecker.GetCaptainPlayerIdAsync(teamId, cancellationToken);
                if (captainId.HasValue && captainId.Value != message.SenderUserId)
                {
                    recipients.Add(captainId.Value);
                }
            }
        }
        foreach (var teamId in teamIds)
        {
            foreach (var memberId in await _membershipChecker.GetActiveMemberPlayerIdsAsync(teamId, cancellationToken))
                if (memberId != message.SenderUserId) recipients.Add(memberId);
        }
        if (message.ReplyToMessageId.HasValue)
        {
            var originalSender = await _dbContext.ChatMessages.AsNoTracking().Where(x => x.Id == message.ReplyToMessageId).Select(x => (Guid?)x.SenderUserId).FirstOrDefaultAsync(cancellationToken);
            if (originalSender.HasValue && originalSender.Value != message.SenderUserId) recipients.Add(originalSender.Value);
        }

        var muted = await _dbContext.ChatMutes.AsNoTracking()
            .Where(x => x.RoomId == room.Id && recipients.Contains(x.UserId) && (x.MutedUntilUtc == null || x.MutedUntilUtc > _clock.UtcNow))
            .Select(x => x.UserId).ToListAsync(cancellationToken);
        recipients.ExceptWith(muted);
        var teamIdText = room.TeamId?.ToString("D") ?? string.Empty;
        foreach (var recipient in recipients)
        {
            var isReply = message.ReplyToMessageId.HasValue && await _dbContext.ChatMessages.AnyAsync(x => x.Id == message.ReplyToMessageId && x.SenderUserId == recipient, cancellationToken);
            await _notifications.PublishAsync(new NotificationRequest(recipient, isReply ? NotificationTypes.ChatReply : NotificationTypes.ChatMention,
                new Dictionary<string, string> { ["senderName"] = "لاعب", ["teamId"] = teamIdText, ["messageId"] = message.Id.ToString("D") },
                $"chat:{message.Id:D}:{recipient:D}"), cancellationToken);
        }
    }

    private async Task<Result> EnsureTeamMemberAsync(Guid teamId, Guid playerId, CancellationToken cancellationToken)
    {
        return await _membershipChecker.IsActiveMemberAsync(teamId, playerId, cancellationToken)
            ? Result.Success()
            : Result.Failure(ChatErrors.NotTeamMember);
    }

    private async Task<Result> EnsureDirectTeamCaptainAsync(
        Guid teamId,
        Guid otherTeamId,
        Guid playerId,
        CancellationToken cancellationToken)
    {
        return await IsDirectTeamCaptainAsync(teamId, otherTeamId, playerId, cancellationToken)
            ? Result.Success()
            : Result.Failure(ChatErrors.NotCaptain);
    }

    private async Task<bool> IsDirectTeamCaptainAsync(
        Guid? teamId,
        Guid? otherTeamId,
        Guid playerId,
        CancellationToken cancellationToken)
    {
        if (!teamId.HasValue || !otherTeamId.HasValue || teamId == otherTeamId)
        {
            return false;
        }

        return await _captaincyChecker.IsCaptainOrViceCaptainAsync(teamId.Value, playerId, cancellationToken)
            || await _captaincyChecker.IsCaptainOrViceCaptainAsync(otherTeamId.Value, playerId, cancellationToken);
    }

    private Task<bool> IsBannedAsync(Guid userId, Guid roomId, CancellationToken cancellationToken) =>
        _dbContext.ChatBans.AnyAsync(ban => ban.UserId == userId
            && (ban.RoomId == null || ban.RoomId == roomId)
            && (ban.ExpiresAtUtc == null || ban.ExpiresAtUtc > _clock.UtcNow), cancellationToken);

    private async Task<ChatRoom> GetOrCreateGlobalRoomAsync(CancellationToken cancellationToken)
    {
        var room = await _dbContext.ChatRooms.FirstOrDefaultAsync(r => r.Type == ChatRoomType.Global, cancellationToken);
        if (room is not null)
        {
            return room;
        }

        room = ChatRoom.CreateGlobal(Guid.NewGuid(), _clock.UtcNow);
        _dbContext.ChatRooms.Add(room);
        return await SaveNewRoomAsync(room, cancellationToken);
    }

    private async Task<ChatRoom> GetOrCreateTeamRoomAsync(Guid teamId, CancellationToken cancellationToken)
    {
        var room = await _dbContext.ChatRooms.FirstOrDefaultAsync(
            r => r.Type == ChatRoomType.Team && r.TeamId == teamId,
            cancellationToken);
        if (room is not null)
        {
            return room;
        }

        room = ChatRoom.CreateTeam(Guid.NewGuid(), teamId, _clock.UtcNow);
        _dbContext.ChatRooms.Add(room);
        return await SaveNewRoomAsync(room, cancellationToken);
    }

    private async Task<ChatRoom> GetOrCreateTeamDirectRoomAsync(
        Guid teamId,
        Guid otherTeamId,
        CancellationToken cancellationToken)
    {
        var ordered = teamId.CompareTo(otherTeamId) < 0
            ? (First: teamId, Second: otherTeamId)
            : (First: otherTeamId, Second: teamId);
        var room = await _dbContext.ChatRooms.FirstOrDefaultAsync(
            candidate => candidate.Type == ChatRoomType.TeamDirect
                && candidate.TeamId == ordered.First
                && candidate.OtherTeamId == ordered.Second,
            cancellationToken);
        if (room is not null)
        {
            return room;
        }

        room = ChatRoom.CreateTeamDirect(Guid.NewGuid(), teamId, otherTeamId, _clock.UtcNow);
        _dbContext.ChatRooms.Add(room);
        return await SaveNewRoomAsync(room, cancellationToken);
    }

    private async Task<ChatRoom> SaveNewRoomAsync(ChatRoom room, CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return room;
        }
        catch (DbUpdateException)
        {
            _dbContext.ChangeTracker.Clear();
            var existing = await _dbContext.ChatRooms.FirstOrDefaultAsync(
                candidate => candidate.Type == room.Type
                    && candidate.TeamId == room.TeamId
                    && (room.Type != ChatRoomType.TeamDirect || candidate.OtherTeamId == room.OtherTeamId),
                cancellationToken);
            if (existing is null)
            {
                throw;
            }

            return existing;
        }
    }
}
