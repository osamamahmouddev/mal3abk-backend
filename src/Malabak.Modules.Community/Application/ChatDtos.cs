namespace Malabak.Modules.Community.Application;

public sealed record ChatMessageDto(
    Guid Id,
    Guid RoomId,
    Guid SenderUserId,
    string Body,
    DateTime CreatedAtUtc,
    bool IsDeleted,
    Guid? ReplyToMessageId,
    IReadOnlyList<ChatMentionDto> Mentions,
    IReadOnlyList<ChatReactionCountDto>? Reactions = null,
    string? SenderName = null,
    bool IsMine = false,
    int SeenCount = 0,
    bool SenderIsMalabakMemberVerified = false);

public sealed record ChatMessageReaderDto(Guid UserId, string DisplayName, DateTime SeenAtUtc);

public sealed record ChatMessageReadersDto(Guid MessageId, int TotalCount, IReadOnlyList<ChatMessageReaderDto> Readers);

public sealed record ChatMentionDto(Guid TargetId, string Type);

public sealed record ChatMessagePageDto(
    IReadOnlyList<ChatMessageDto> Items,
    DateTime? NextBeforeUtc,
    Guid? NextBeforeId);

public sealed record SendChatMessageRequest(
    string Body,
    Guid? ReplyToMessageId = null,
    IReadOnlyList<Guid>? MentionedUserIds = null,
    IReadOnlyList<Guid>? MentionedTeamIds = null);

public sealed record ChatMuteDto(bool IsMuted, DateTime? MutedUntilUtc);
public sealed record GlobalChatPermissionsDto(bool CanSendLinks);
public sealed record SetChatMuteRequest(DateTime? MutedUntilUtc);

public sealed record SetChatReactionRequest(string Reaction);
public sealed record ChatReactionCountDto(string Reaction, int Count, bool ReactedByMe);
public sealed record ChatMessageReactionsDto(Guid MessageId, IReadOnlyList<ChatReactionCountDto> Items);
public sealed record ChatUnreadRoomDto(Guid RoomId, Guid? TeamId, bool IsGlobal, int UnreadCount, int MentionCount, Guid? OtherTeamId = null);
public sealed record ChatUnreadSummaryDto(int TotalUnread, int TotalMentions, IReadOnlyList<ChatUnreadRoomDto> Rooms);

public sealed record ChatDirectRoomDto(
    Guid RoomId,
    Guid TeamId,
    string TeamName,
    Guid OtherTeamId,
    string OtherTeamName);

public sealed record ReportChatMessageRequest(string Reason);

public sealed record AdminChatMessageDto(
    Guid Id,
    Guid RoomId,
    Guid SenderUserId,
    string Body,
    DateTime CreatedAtUtc,
    string Status,
    string? SenderName = null,
    bool IsGlobal = false,
    string? TeamName = null,
    string? OtherTeamName = null);

public sealed record AdminChatMessagePageDto(
    IReadOnlyList<AdminChatMessageDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record AdminChatBanRequest(
    Guid UserId,
    Guid? RoomId,
    string Reason,
    DateTime? ExpiresAtUtc);

public sealed record AdminChatDeleteRequest(string Reason);

public sealed record AdminChatReportDto(
    Guid Id,
    Guid MessageId,
    Guid ReporterUserId,
    string Reason,
    string Status,
    DateTime CreatedAtUtc,
    Guid? ReviewedByUserId,
    DateTime? ReviewedAtUtc,
    AdminChatMessageDto? Message);

public sealed record AdminChatReportPageDto(
    IReadOnlyList<AdminChatReportDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ReviewChatReportRequest(string Status);

public sealed record AdminChatBanDto(
    Guid Id,
    Guid UserId,
    Guid? RoomId,
    string Reason,
    DateTime? ExpiresAtUtc,
    Guid CreatedByUserId,
    DateTime CreatedAtUtc);

public sealed record AdminChatBanPageDto(
    IReadOnlyList<AdminChatBanDto> Items,
    int Page,
    int PageSize,
    int TotalCount);
