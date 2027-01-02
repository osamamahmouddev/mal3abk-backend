namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignSendInput(Guid RequestId, Guid? MessageId, long Version);
