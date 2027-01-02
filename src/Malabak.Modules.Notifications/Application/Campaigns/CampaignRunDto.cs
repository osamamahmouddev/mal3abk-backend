namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignRunDto(Guid Id, Guid CampaignId, Guid MessageId, string TitleAr, string BodyAr, string TitleEn, string BodyEn, DateTime CreatedAtUtc, bool Manual, int Queued, int Skipped, bool FanoutComplete, bool Cancelled, int PushSent, int PushPending, int PushFailed);
