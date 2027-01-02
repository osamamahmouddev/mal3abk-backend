using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Application;

public static class ChatErrors
{
    public static readonly Error RoomNotFound = Error.NotFound("Chat.RoomNotFound", "The chat room was not found.");
    public static readonly Error NotTeamMember = Error.Forbidden("Chat.NotTeamMember", "You are not a member of this team.");
    public static readonly Error NotCaptain = Error.Forbidden("Chat.NotCaptain", "Only the team captain can perform this action.");
    public static readonly Error MessageNotFound = Error.NotFound("Chat.MessageNotFound", "The chat message was not found.");
    public static readonly Error MessageRejected = Error.Validation("Chat.MessageRejected", "The message contains content that is not allowed.");
    public static readonly Error LinksRequireVerifiedMember = Error.Forbidden("Chat.LinksRequireVerifiedMember", "Only verified Mal3abk members can share links in the global chat.");
    public static readonly Error EmptyMessage = Error.Validation("Chat.EmptyMessage", "The message cannot be empty.");
    public static readonly Error MessageTooLong = Error.Validation("Chat.MessageTooLong", "The message is too long.");
    public static readonly Error ReportNotFound = Error.NotFound("Chat.ReportNotFound", "The chat report was not found.");
    public static readonly Error DuplicateReport = Error.Conflict("Chat.DuplicateReport", "You have already reported this message.");
    public static readonly Error BanNotFound = Error.NotFound("Chat.BanNotFound", "The chat ban was not found.");
    public static readonly Error InvalidReportStatus = Error.Validation("Chat.InvalidReportStatus", "The report status is invalid.");
}
