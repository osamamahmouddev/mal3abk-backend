namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignDto(Guid Id, string Name, Domain.Campaigns.CampaignFrequency Frequency, int MinuteOfDay, int WeekDay, DateTime? OnceAtUtc, DateTime? NextDueAtUtc, bool Enabled, long Version, IReadOnlyList<CampaignMessageDto> Messages);
