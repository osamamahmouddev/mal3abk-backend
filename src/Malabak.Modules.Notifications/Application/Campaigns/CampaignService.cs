using Malabak.Modules.Notifications.Domain;
using Malabak.Modules.Notifications.Domain.Campaigns;
using Malabak.Modules.Notifications.Infrastructure;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed class CampaignService(NotificationsDbContext db, IClock clock)
{
    public async Task<CampaignPage> ListAsync(int page, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 100000);
        var query = db.Campaigns.AsNoTracking().Where(x => !x.IsDeleted);
        var count = await query.CountAsync(ct);
        var items = await query.Include(x => x.Messages).OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).Skip((page - 1) * 20).Take(20).ToListAsync(ct);
        return new(items.Select(Map).ToList(), count, page, 20);
    }

    public async Task<Result<CampaignDto>> SaveAsync(Guid? id, CampaignInput input, CancellationToken ct)
    {
        var campaign = id.HasValue ? await LoadAsync(id.Value, ct) : NotificationCampaign.Create(Guid.CreateVersion7(), clock.UtcNow);
        if (campaign is null) return Result.Failure<CampaignDto>(CampaignErrors.NotFound);
        if (id.HasValue && campaign.Version != input.Version) return Result.Failure<CampaignDto>(CampaignErrors.Stale);
        var result = campaign.Configure(input.Name, input.Frequency, input.MinuteOfDay, input.WeekDay, input.OnceAtUtc, input.Enabled, clock.UtcNow, clock.CairoTimeZone);
        if (result.IsFailure) return Result.Failure<CampaignDto>(result.Error);
        if (!id.HasValue) db.Campaigns.Add(campaign);
        return await CommitAsync(campaign, ct);
    }

    public async Task<Result<CampaignDto>> MessageAsync(Guid id, Guid? messageId, CampaignMessageInput input, CancellationToken ct)
    {
        var campaign = await LoadAsync(id, ct);
        if (campaign is null) return Result.Failure<CampaignDto>(CampaignErrors.NotFound);
        if (campaign.Version != input.Version) return Result.Failure<CampaignDto>(CampaignErrors.Stale);
        var result = campaign.SaveMessage(messageId, input.TitleAr, input.BodyAr, input.TitleEn, input.BodyEn, input.Destination, clock.UtcNow);
        return result.IsFailure ? Result.Failure<CampaignDto>(result.Error) : await CommitAsync(campaign, ct);
    }

    public async Task<Result<CampaignDto>> ActionAsync(Guid id, long version, string action, Guid? messageId, CancellationToken ct)
    {
        var campaign = await LoadAsync(id, ct);
        if (campaign is null) return Result.Failure<CampaignDto>(CampaignErrors.NotFound);
        if (campaign.Version != version) return Result.Failure<CampaignDto>(CampaignErrors.Stale);
        if (action == "delete-message")
        {
            var result = campaign.DeleteMessage(messageId ?? Guid.Empty, clock.UtcNow);
            if (result.IsFailure) return Result.Failure<CampaignDto>(result.Error);
        }
        else if (action == "delete") campaign.Delete(clock.UtcNow);
        else campaign.Pause(clock.UtcNow);
        return await CommitAsync(campaign, ct);
    }

    public async Task<Result<CampaignRunDto>> SendNowAsync(Guid id, CampaignSendInput input, CancellationToken ct)
    {
        if (input.RequestId == Guid.Empty) return Result.Failure<CampaignRunDto>(CampaignErrors.Invalid);
        var existing = await db.CampaignRuns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.RequestId, ct);
        if (existing is not null)
            return existing.CampaignId == id ? Run(existing) : Result.Failure<CampaignRunDto>(CampaignErrors.Stale);
        var campaign = await LoadAsync(id, ct);
        if (campaign is null) return Result.Failure<CampaignRunDto>(CampaignErrors.NotFound);
        if (campaign.Version != input.Version) return Result.Failure<CampaignRunDto>(CampaignErrors.Stale);
        var message = campaign.PickMessage(input.MessageId);
        if (message is null) return Result.Failure<CampaignRunDto>(CampaignErrors.Empty);
        var run = CampaignRun.Create(input.RequestId, campaign, message, clock.UtcNow, clock.UtcNow, true);
        campaign.RecordRun(clock.UtcNow, clock.CairoTimeZone, true);
        db.CampaignRuns.Add(run);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Result.Failure<CampaignRunDto>(CampaignErrors.Stale); }
        catch (DbUpdateException) { return Result.Failure<CampaignRunDto>(CampaignErrors.Stale); }
        return Run(run);
    }

    public async Task<CampaignRunPage> RunsAsync(Guid id, int page, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 100000);
        var query = db.CampaignRuns.AsNoTracking().Where(r => r.CampaignId == id);
        var count = await query.CountAsync(ct);
        var runs = await query.OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id).Skip((page - 1) * 20).Take(20).ToListAsync(ct);
        var ids = runs.Select(r => r.Id).ToArray();
        var deliveries = await (from push in db.PushDeliveries.AsNoTracking()
                                join notification in db.Notifications.AsNoTracking() on push.NotificationId equals notification.Id
                                where notification.CampaignRunId != null && ids.Contains(notification.CampaignRunId.Value)
                                group push by new { RunId = notification.CampaignRunId, push.Status } into g
                                select new { g.Key.RunId, g.Key.Status, Count = g.Count() }).ToListAsync(ct);
        var campaigns = await db.Campaigns.AsNoTracking().Where(c => c.Id == id).Select(c => new { c.StopGeneration, c.IsDeleted }).FirstOrDefaultAsync(ct);
        var result = runs.Select(r => Run(r) with
        {
            Cancelled = r.Cancelled || campaigns is null || campaigns.IsDeleted || campaigns.StopGeneration != r.Generation,
            PushSent = deliveries.Where(d => d.RunId == r.Id && d.Status == PushStatus.Sent).Sum(d => d.Count),
            PushPending = deliveries.Where(d => d.RunId == r.Id && d.Status == PushStatus.Pending).Sum(d => d.Count),
            PushFailed = deliveries.Where(d => d.RunId == r.Id && d.Status == PushStatus.Failed).Sum(d => d.Count)
        }).ToList();
        return new(result, count, page, 20);
    }

    private Task<NotificationCampaign?> LoadAsync(Guid id, CancellationToken ct) => db.Campaigns.Include(x => x.Messages).FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct);
    private async Task<Result<CampaignDto>> CommitAsync(NotificationCampaign campaign, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Result.Failure<CampaignDto>(CampaignErrors.Stale); }
        return Map(campaign);
    }
    public static CampaignDto Map(NotificationCampaign c) => new(c.Id, c.Name, c.Frequency, c.MinuteOfDay, c.WeekDay, c.OnceAtUtc,
        c.NextDueAtUtc, c.Enabled, c.Version, c.Messages.Where(m => !m.IsDeleted).OrderBy(m => m.Position).ThenBy(m => m.Id)
            .Select(m => new CampaignMessageDto(m.Id, m.TitleAr, m.BodyAr, m.TitleEn, m.BodyEn, m.Destination)).ToList());
    private static CampaignRunDto Run(CampaignRun r) => new(r.Id, r.CampaignId, r.MessageId, r.TitleAr, r.BodyAr, r.TitleEn, r.BodyEn, r.CreatedAtUtc, r.Manual, r.Queued, r.Skipped, r.CompletedAtUtc != null, r.Cancelled, 0, 0, 0);
}
