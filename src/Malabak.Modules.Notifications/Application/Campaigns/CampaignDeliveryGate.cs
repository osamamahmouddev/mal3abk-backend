using Malabak.Modules.Notifications.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Notifications.Application.Campaigns;

public static class CampaignDeliveryGate
{
    public static Task<bool> CanDeliverAsync(NotificationsDbContext db, Guid runId, CancellationToken ct) =>
        (from run in db.CampaignRuns.AsNoTracking()
         join campaign in db.Campaigns.AsNoTracking() on run.CampaignId equals campaign.Id
         where run.Id == runId && !run.Cancelled && !campaign.IsDeleted && run.Generation == campaign.StopGeneration
         select run.Id).AnyAsync(ct);
}
