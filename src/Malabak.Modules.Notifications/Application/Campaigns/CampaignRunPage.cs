namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignRunPage(IReadOnlyList<CampaignRunDto> Items, int TotalCount, int Page, int PageSize);
