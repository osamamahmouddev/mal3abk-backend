namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignMessageDto(Guid Id, string TitleAr, string BodyAr, string TitleEn, string BodyEn, Domain.Campaigns.CampaignDestination Destination);
