using Malabak.SharedKernel;

namespace Malabak.Modules.Notifications.Domain.Campaigns;

public static class CampaignErrors
{
    public static readonly Error NotFound = Error.NotFound("Campaign.NotFound", "Campaign or message not found.");
    public static readonly Error Invalid = Error.Validation("Campaign.Invalid", "Check the message, name, frequency and future schedule.");
    public static readonly Error Empty = Error.Validation("Campaign.Empty", "Add a message before enabling or sending the campaign.");
    public static readonly Error Stale = Error.Conflict("Campaign.Stale", "The campaign changed. Reload and retry.");
}
