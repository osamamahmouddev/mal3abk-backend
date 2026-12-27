using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Domain.Events;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed class InternalGameNotificationHandler(
    IMatchesDbContext db, ITeamMembershipChecker membership, INotificationPublisher publisher)
    : IDomainEventHandler<InternalGameChangedDomainEvent>
{
    public async Task HandleAsync(InternalGameChangedDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var members = await membership.GetActiveMemberPlayerIdsAsync(domainEvent.TeamId, cancellationToken);
        var (ar, en) = domainEvent.Action switch
        {
            "created" => ("تقسيمة جديدة، أكد حضورك", "A new internal game is open for RSVP"),
            "rescheduled" => ("الموعد أو المكان اتغير، أكد حضورك من جديد", "The schedule or location changed; please RSVP again"),
            "finalized" => ("تم اعتماد المجموعات", "The squads have been finalized"),
            "reopened" => ("التوزيع اتغير ويحتاج اعتماد من الكابتن", "The squads need the captain's confirmation again"),
            "cancelled" => ("تم إلغاء التقسيمة", "The internal game was cancelled"),
            _ => ("تم تحديث تفاصيل التقسيمة", "The internal game details changed")
        };
        var responded = domainEvent.Action == "reminder"
            ? await db.InternalGames.Where(x => x.Id == domainEvent.GameId)
                .SelectMany(x => x.Participants).Where(x => x.Attendance != null).Select(x => x.PlayerId).ToListAsync(cancellationToken)
            : [];
        foreach (var playerId in members.Except(responded))
        {
            await publisher.PublishAsync(new NotificationRequest(playerId,
                domainEvent.Action == "reminder" ? NotificationTypes.InternalGameReminder : NotificationTypes.InternalGameChanged,
                new Dictionary<string, string>
                {
                    ["internalGameId"] = domainEvent.GameId.ToString("D"),
                    ["teamId"] = domainEvent.TeamId.ToString("D"),
                    ["title"] = domainEvent.Title,
                    ["actionAr"] = ar,
                    ["actionEn"] = en
                }, $"internal-game:{domainEvent.EventId}"), cancellationToken);
        }
    }
}
