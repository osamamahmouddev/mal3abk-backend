using Malabak.SharedKernel;

namespace Malabak.Modules.Notifications.Domain.Campaigns;

public sealed class CampaignRun : Entity<Guid>
{
    public Guid CampaignId { get; private set; }
    public Guid MessageId { get; private set; }
    public DateTime ScheduledAtUtc { get; private set; }
    public bool Manual { get; private set; }
    public long Generation { get; private set; }
    public long Version { get; private set; }
    public string TitleAr { get; private set; } = "";
    public string BodyAr { get; private set; } = "";
    public string TitleEn { get; private set; } = "";
    public string BodyEn { get; private set; } = "";
    public CampaignDestination Destination { get; private set; }
    public Guid? Cursor { get; private set; }
    public int Queued { get; private set; }
    public int Skipped { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public bool Cancelled { get; private set; }
    private CampaignRun() { }

    public static CampaignRun Create(Guid id, NotificationCampaign campaign, CampaignMessage message, DateTime scheduledAtUtc, DateTime now, bool manual) => new()
    {
        Id = id,
        CampaignId = campaign.Id,
        MessageId = message.Id,
        ScheduledAtUtc = scheduledAtUtc,
        CreatedAtUtc = now,
        Generation = campaign.StopGeneration,
        Manual = manual,
        TitleAr = message.TitleAr,
        BodyAr = message.BodyAr,
        TitleEn = message.TitleEn,
        BodyEn = message.BodyEn,
        Destination = message.Destination
    };

    public void Advance(Guid? cursor, int queued, int skipped, bool completed, DateTime now)
    {
        Cursor = cursor; Queued += queued; Skipped += skipped; Version++; UpdatedAtUtc = now;
        if (completed) CompletedAtUtc = now;
    }
    public void Cancel(DateTime now) { Cancelled = true; CompletedAtUtc = now; Version++; UpdatedAtUtc = now; }
}
