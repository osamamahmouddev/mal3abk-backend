namespace Malabak.Modules.Notifications.Domain.Campaigns;

public static class CampaignSchedule
{
    public static DateTime DayStartUtc(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        return zone.IsAmbiguousTime(local)
            ? DateTime.SpecifyKind(local - zone.GetAmbiguousTimeOffsets(local).Min(), DateTimeKind.Utc)
            : TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    public static DateTime? Next(CampaignFrequency frequency, int minuteOfDay, int weekDay, DateTime? onceAtUtc, DateTime nowUtc, TimeZoneInfo zone)
    {
        if (frequency == CampaignFrequency.Manual) return null;
        if (frequency == CampaignFrequency.Once) return onceAtUtc > nowUtc ? onceAtUtc : null;
        var today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date;
        for (var offset = 0; offset <= 8; offset++)
        {
            var local = DateTime.SpecifyKind(today.AddDays(offset).AddMinutes(minuteOfDay), DateTimeKind.Unspecified);
            if (frequency == CampaignFrequency.Weekly && (int)local.DayOfWeek != weekDay) continue;
            // Resolve a skipped wall-clock minute forward and an ambiguous minute once, at the later instant.
            while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
            var utc = zone.IsAmbiguousTime(local)
                ? DateTime.SpecifyKind(local - zone.GetAmbiguousTimeOffsets(local).Min(), DateTimeKind.Utc)
                : TimeZoneInfo.ConvertTimeToUtc(local, zone);
            if (utc > nowUtc) return utc;
        }
        return null;
    }
}
