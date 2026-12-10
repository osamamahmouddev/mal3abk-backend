using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatReport : Entity<Guid>
{
    public Guid MessageId { get; private set; }
    public Guid ReporterUserId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public ChatReportStatus Status { get; private set; } = ChatReportStatus.Open;
    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }

    private ChatReport()
    {
    }

    public static ChatReport Create(Guid id, Guid messageId, Guid reporterUserId, string reason, DateTime nowUtc)
    {
        if (messageId == Guid.Empty || reporterUserId == Guid.Empty || string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("A chat report requires a message, reporter and reason.");
        }

        return new ChatReport
        {
            Id = id,
            MessageId = messageId,
            ReporterUserId = reporterUserId,
            Reason = reason.Trim(),
            CreatedAtUtc = nowUtc
        };
    }

    public void Review(ChatReportStatus status, Guid reviewerUserId, DateTime reviewedAtUtc)
    {
        if (status == ChatReportStatus.Open || reviewerUserId == Guid.Empty)
        {
            throw new ArgumentException("A report review requires a terminal status and reviewer.");
        }

        Status = status;
        ReviewedByUserId = reviewerUserId;
        ReviewedAtUtc = reviewedAtUtc;
    }
}
