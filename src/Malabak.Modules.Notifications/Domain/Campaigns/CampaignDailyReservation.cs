namespace Malabak.Modules.Notifications.Domain.Campaigns;

public sealed class CampaignDailyReservation
{
    public Guid UserId { get; private set; }
    public DateOnly CairoDay { get; private set; }
    private CampaignDailyReservation() { }
    public static CampaignDailyReservation Create(Guid userId, DateOnly day) => new() { UserId = userId, CairoDay = day };
}
