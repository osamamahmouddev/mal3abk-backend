using Malabak.SharedKernel;

namespace Malabak.Modules.Notifications.Domain.Campaigns;

public sealed class NotificationCampaign : Entity<Guid>
{
    public string Name { get; private set; } = "";
    public CampaignFrequency Frequency { get; private set; }
    public int MinuteOfDay { get; private set; }
    public int WeekDay { get; private set; }
    public DateTime? OnceAtUtc { get; private set; }
    public DateTime? NextDueAtUtc { get; private set; }
    public bool Enabled { get; private set; }
    public long Version { get; private set; }
    public long StopGeneration { get; private set; }
    public long MessageSequence { get; private set; }
    private readonly List<CampaignMessage> _messages = [];
    public IReadOnlyCollection<CampaignMessage> Messages => _messages.AsReadOnly();
    private NotificationCampaign() { }

    public static NotificationCampaign Create(Guid id, DateTime now) => new() { Id = id, CreatedAtUtc = now };

    public Result Configure(string name, CampaignFrequency frequency, int minuteOfDay, int weekDay, DateTime? onceAtUtc, bool enabled, DateTime now, TimeZoneInfo zone)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || !Enum.IsDefined(frequency) || minuteOfDay is < 0 or > 1439 || weekDay is < 0 or > 6 ||
            (frequency == CampaignFrequency.Once && (onceAtUtc?.Kind != DateTimeKind.Utc || onceAtUtc <= now || onceAtUtc is null)))
            return Result.Failure(CampaignErrors.Invalid);
        if (enabled && !_messages.Any(m => !m.IsDeleted)) return Result.Failure(CampaignErrors.Empty);
        Name = name.Trim(); Frequency = frequency; MinuteOfDay = minuteOfDay; WeekDay = weekDay; OnceAtUtc = onceAtUtc;
        Enabled = enabled && frequency != CampaignFrequency.Manual;
        NextDueAtUtc = Enabled ? CampaignSchedule.Next(frequency, minuteOfDay, weekDay, onceAtUtc, now, zone) : null;
        Changed(now);
        return Result.Success();
    }

    public Result<CampaignMessage> SaveMessage(Guid? messageId, string titleAr, string bodyAr, string? titleEn, string? bodyEn, CampaignDestination destination, DateTime now)
    {
        if (!CampaignMessage.Valid(titleAr, bodyAr, titleEn, bodyEn, destination)) return Result.Failure<CampaignMessage>(CampaignErrors.Invalid);
        var message = messageId.HasValue ? _messages.Find(m => m.Id == messageId && !m.IsDeleted) : null;
        if (messageId.HasValue && message is null) return Result.Failure<CampaignMessage>(CampaignErrors.NotFound);
        if (message is null)
        {
            if (_messages.Count(m => !m.IsDeleted) >= 50) return Result.Failure<CampaignMessage>(CampaignErrors.Invalid);
            var position = _messages.Count == 0 ? 0 : _messages.Max(m => m.Position) + 1;
            message = CampaignMessage.Create(Id, position, titleAr, bodyAr, titleEn, bodyEn, destination, now);
            _messages.Add(message);
        }
        else message.Update(titleAr, bodyAr, titleEn, bodyEn, destination, now);
        Changed(now);
        return message;
    }

    public Result DeleteMessage(Guid messageId, DateTime now)
    {
        var message = _messages.Find(m => m.Id == messageId && !m.IsDeleted);
        if (message is null) return Result.Failure(CampaignErrors.NotFound);
        message.Delete(now);
        if (!_messages.Any(m => !m.IsDeleted)) { Enabled = false; NextDueAtUtc = null; }
        Changed(now);
        return Result.Success();
    }

    public void Pause(DateTime now) { Enabled = false; NextDueAtUtc = null; Changed(now); }
    public void Delete(DateTime now) { Pause(now); IsDeleted = true; DeletedAtUtc = now; }

    public CampaignMessage? PickMessage(Guid? id = null)
    {
        var messages = _messages.Where(m => !m.IsDeleted).OrderBy(m => m.Position).ThenBy(m => m.Id).ToList();
        if (id.HasValue) return messages.Find(m => m.Id == id);
        return messages.Count == 0 ? null : messages[(int)(MessageSequence % messages.Count)];
    }

    public void RecordRun(DateTime now, TimeZoneInfo zone, bool manual)
    {
        MessageSequence++;
        if (!manual) NextDueAtUtc = CampaignSchedule.Next(Frequency, MinuteOfDay, WeekDay, OnceAtUtc, now, zone);
        Version++; UpdatedAtUtc = now;
    }

    private void Changed(DateTime now) { Version++; StopGeneration++; UpdatedAtUtc = now; }
}
