using Malabak.Modules.Notifications.Domain;
using Malabak.Modules.Notifications.Domain.Campaigns;
using Malabak.Modules.Notifications.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed class CampaignWorker(NotificationsDbContext db, IUserAccountsContract accounts, IClock clock)
{
    public const int BatchSize = 100;
    public async Task ScheduleAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var campaigns = await db.Campaigns.Include(c => c.Messages)
            .Where(c => !c.IsDeleted && c.Enabled && c.NextDueAtUtc <= now)
            .OrderBy(c => c.NextDueAtUtc).Take(10).ToListAsync(ct);
        foreach (var campaign in campaigns)
        {
            var message = campaign.PickMessage();
            if (message is null) { campaign.Pause(now); continue; }
            db.CampaignRuns.Add(CampaignRun.Create(Guid.CreateVersion7(), campaign, message, campaign.NextDueAtUtc!.Value, now, false));
            // Advance from now, not the old due date, so downtime never replays a burst of missed days.
            campaign.RecordRun(now, clock.CairoTimeZone, false);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task ProcessAsync(CancellationToken ct)
    {
        var runs = await db.CampaignRuns.Where(r => r.CompletedAtUtc == null).OrderBy(r => r.CreatedAtUtc).Take(10).ToListAsync(ct);
        foreach (var run in runs)
        {
            if (!await CampaignDeliveryGate.CanDeliverAsync(db, run.Id, ct)) { run.Cancel(clock.UtcNow); continue; }
            // Consent is controlled by the existing mobile privacy screen. Scan accounts rather than
            // preference rows, so a granted consent works without creating a second settings record.
            var audience = await accounts.GetNotificationAudiencePageAsync(run.Cursor, BatchSize, ct);
            var candidates = audience.Select(a => a.UserId).ToList();
            var preferences = await db.Preferences.AsNoTracking()
                .Where(p => p.Category == NotificationCategory.Marketing && candidates.Contains(p.UserId))
                .ToDictionaryAsync(p => p.UserId, ct);
            var day = clock.CairoToday;
            var start = CampaignSchedule.DayStartUtc(day, clock.CairoTimeZone);
            var end = CampaignSchedule.DayStartUtc(day.AddDays(1), clock.CairoTimeZone);
            var reserved = (await db.CampaignReservations.Where(r => r.CairoDay == day && candidates.Contains(r.UserId)).Select(r => r.UserId).ToListAsync(ct)).ToHashSet();
            var transactional = run.Manual ? new HashSet<Guid>() : (await db.Notifications.AsNoTracking()
                .Where(n => candidates.Contains(n.UserId) && n.Category != NotificationCategory.Marketing && n.CreatedAtUtc >= start && n.CreatedAtUtc < end)
                .Select(n => n.UserId).Distinct().ToListAsync(ct)).ToHashSet();
            var queued = 0;
            foreach (var member in audience)
            {
                var userId = member.UserId;
                preferences.TryGetValue(userId, out var preference);
                var optedIn = preference is null ? member.MarketingConsent == true : preference.InAppEnabled || preference.PushEnabled;
                if (!member.IsPlayer || member.MarketingConsent == false || !optedIn ||
                    (!run.Manual && (reserved.Contains(userId) || transactional.Contains(userId)))) continue;
                if (reserved.Add(userId)) db.CampaignReservations.Add(CampaignDailyReservation.Create(userId, day));
                db.Outbox.Add(NotificationOutboxMessage.Create(userId, NotificationTypes.MarketingCampaign,
                    new Dictionary<string, string>
                    {
                        ["titleAr"] = run.TitleAr,
                        ["bodyAr"] = run.BodyAr,
                        ["titleEn"] = run.TitleEn,
                        ["bodyEn"] = run.BodyEn,
                        ["destination"] = ((int)run.Destination).ToString(System.Globalization.CultureInfo.InvariantCulture)
                    }, $"campaign:{run.Id:N}:{userId:N}", clock.UtcNow, run.Id));
                queued++;
            }
            run.Advance(candidates.Count == 0 ? run.Cursor : candidates[^1], queued, candidates.Count - queued, candidates.Count < BatchSize, clock.UtcNow);
            // Outbox messages, daily reservations and cursor advance commit or roll back together.
            await db.SaveChangesAsync(ct);
        }
        await db.SaveChangesAsync(ct);
    }
}
