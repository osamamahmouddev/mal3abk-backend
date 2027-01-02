namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed record CampaignInput(string Name, Domain.Campaigns.CampaignFrequency Frequency, int MinuteOfDay, int WeekDay, DateTime? OnceAtUtc, bool Enabled, long Version = 0);
