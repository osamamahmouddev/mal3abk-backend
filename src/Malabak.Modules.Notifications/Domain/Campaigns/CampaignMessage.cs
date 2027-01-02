using Malabak.SharedKernel;

namespace Malabak.Modules.Notifications.Domain.Campaigns;

public sealed class CampaignMessage : Entity<Guid>
{
    public Guid CampaignId { get; private set; }
    public int Position { get; private set; }
    public string TitleAr { get; private set; } = "";
    public string BodyAr { get; private set; } = "";
    public string TitleEn { get; private set; } = "";
    public string BodyEn { get; private set; } = "";
    public CampaignDestination Destination { get; private set; }
    private CampaignMessage() { }

    internal static CampaignMessage Create(Guid campaignId, int position, string titleAr, string bodyAr, string? titleEn, string? bodyEn, CampaignDestination destination, DateTime now)
    {
        var message = new CampaignMessage { Id = Guid.CreateVersion7(), CampaignId = campaignId, Position = position, CreatedAtUtc = now };
        message.Update(titleAr, bodyAr, titleEn, bodyEn, destination, now);
        return message;
    }

    internal void Update(string titleAr, string bodyAr, string? titleEn, string? bodyEn, CampaignDestination destination, DateTime now)
    {
        TitleAr = titleAr.Trim(); BodyAr = bodyAr.Trim();
        TitleEn = string.IsNullOrWhiteSpace(titleEn) ? TitleAr : titleEn.Trim();
        BodyEn = string.IsNullOrWhiteSpace(bodyEn) ? BodyAr : bodyEn.Trim();
        Destination = destination; UpdatedAtUtc = now;
    }

    internal void Delete(DateTime now) { IsDeleted = true; DeletedAtUtc = now; }

    public static bool Valid(string? titleAr, string? bodyAr, string? titleEn, string? bodyEn, CampaignDestination destination) =>
        !string.IsNullOrWhiteSpace(titleAr) && titleAr.Length <= 120 && !string.IsNullOrWhiteSpace(bodyAr) && bodyAr.Length <= 1000 &&
        (titleEn?.Length ?? 0) <= 120 && (bodyEn?.Length ?? 0) <= 1000 && Enum.IsDefined(destination) &&
        !(titleAr + bodyAr + titleEn + bodyEn).Any(c => char.IsControl(c) && c != '\n');
}
