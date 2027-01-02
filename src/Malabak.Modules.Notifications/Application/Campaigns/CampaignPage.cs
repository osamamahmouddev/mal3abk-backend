namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignPage(IReadOnlyList<CampaignDto> Items, int TotalCount, int Page, int PageSize);
