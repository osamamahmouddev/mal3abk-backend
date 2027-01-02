namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignMessageInput(string TitleAr, string BodyAr, string? TitleEn, string? BodyEn, Domain.Campaigns.CampaignDestination Destination, long Version);
