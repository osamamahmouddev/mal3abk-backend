using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Matches.BookingWatch;

/// <summary>What one pass of the watch did, for logs and tests.</summary>
public sealed record MatchBookingWatchResult(int Reminded, int SlotsTaken, int CancelledUnbooked);

/// <summary>
/// Keeps agreed matches honest about their pitch. A match counts as booked when its Malabak booking still holds the slot or
/// a member confirmed the outside pitch. Until then the captains are reminded <see cref="Match.BookingReminderLead"/>
/// before kick-off, told when the hour gets booked by someone else at a Malabak venue (so they pick another), and the match
/// is called off for both teams once <see cref="Match.BookingDeadline"/> before kick-off passes. Safe to run on several
/// instances: each step is recorded on the match and notifications are de-duplicated.
/// </summary>
public sealed class MatchBookingWatch
{
    /// <summary>How far ahead the watch looks; reminders and slot checks only matter for the coming day.</summary>
    public static readonly TimeSpan Horizon = TimeSpan.FromHours(24);

    private readonly IMatchesDbContext _dbContext;
    private readonly IBookingActivityReader _bookings;
    private readonly IUpcomingBookingsReader _slots;
    private readonly IVenueCapacityReader _capacity;
    private readonly ITeamCaptaincyChecker _teams;
    private readonly INotificationPublisher _notifications;
    private readonly IClock _clock;

    public MatchBookingWatch(
        IMatchesDbContext dbContext,
        IBookingActivityReader bookings,
        IUpcomingBookingsReader slots,
        IVenueCapacityReader capacity,
        ITeamCaptaincyChecker teams,
        INotificationPublisher notifications,
        IClock clock)
    {
        _dbContext = dbContext;
        _bookings = bookings;
        _slots = slots;
        _capacity = capacity;
        _teams = teams;
        _notifications = notifications;
        _clock = clock;
    }

    public async Task<MatchBookingWatchResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var horizon = now + Horizon;
        var matches = await _dbContext.Matches
            // Include overdue scheduled matches as well. If the worker was down or a run failed around the
            // deadline, excluding past starts would leave the match scheduled forever and allow later actions.
            .Where(m => m.Status == MatchStatus.Scheduled && m.ScheduledStartUtc <= horizon)
            .ToListAsync(cancellationToken);
        if (matches.Count == 0)
        {
            return new MatchBookingWatchResult(0, 0, 0);
        }

        var linked = matches.Where(m => m.BookingId is not null).Select(m => m.BookingId!.Value).ToList();
        var holding = await _bookings.GetHoldingAsync(linked, cancellationToken);

        int reminded = 0, taken = 0, cancelled = 0;
        var sends = new List<(Match Match, string Type)>();
        foreach (var match in matches)
        {
            if (IsBooked(match, holding))
            {
                continue;
            }

            if (now >= match.BookingDeadlineUtc)
            {
                if (match.CancelUnbooked(now).IsSuccess)
                {
                    cancelled++;
                    sends.Add((match, NotificationTypes.MatchCancelledNotBooked));
                }

                continue;
            }

            if (match.SlotTakenAtUtc is null && match.VenueId is { } venueId && await IsHourTakenAsync(match, venueId, cancellationToken))
            {
                match.MarkSlotTaken(now);
                taken++;
                sends.Add((match, NotificationTypes.MatchSlotTaken));
                continue;
            }

            if (match.BookingReminderSentAtUtc is null && match.SlotTakenAtUtc is null && now >= match.ScheduledStartUtc - Match.BookingReminderLead)
            {
                match.MarkBookingReminderSent(now);
                reminded++;
                sends.Add((match, NotificationTypes.MatchBookingReminder));
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        foreach (var (match, type) in sends)
        {
            await NotifyCaptainsAsync(match, type, cancellationToken);
        }

        return new MatchBookingWatchResult(reminded, taken, cancelled);
    }

    /// <summary>Booked: the Malabak booking still holds the slot, or a member confirmed the outside pitch.</summary>
    public static bool IsBooked(Match match, IReadOnlySet<Guid> holdingBookings) =>
        (match.BookingId is { } bookingId && holdingBookings.Contains(bookingId))
        || (match.ExternalVenue is not null && match.VenueBookingStatus == VenueBookingStatus.Confirmed);

    /// <summary>The match's pitch (or, when none was picked, every pitch open that day) already has a booking in the hour.</summary>
    private async Task<bool> IsHourTakenAsync(Match match, Guid venueId, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> pitchIds;
        if (match.PitchId is { } pitchId)
        {
            pitchIds = [pitchId];
        }
        else
        {
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(match.ScheduledStartUtc, _clock.CairoTimeZone));
            var open = await _capacity.GetOpenMinutesByPitchAsync(venueId, day, day, cancellationToken);
            pitchIds = open.Where(p => p.OpenMinutes > 0).Select(p => p.PitchId).ToList();
            if (pitchIds.Count == 0)
            {
                return false;
            }
        }

        var busy = await _slots.GetActiveAsync(pitchIds, match.ScheduledStartUtc, match.ScheduledEndUtc, cancellationToken);
        var busyPitches = busy.Where(b => b.BookingId != match.BookingId).Select(b => b.PitchId).ToHashSet();
        return pitchIds.All(busyPitches.Contains);
    }

    private async Task NotifyCaptainsAsync(Match match, string type, CancellationToken cancellationToken)
    {
        var home = await _teams.GetTeamNameAsync(match.HomeTeamId, cancellationToken) ?? string.Empty;
        var away = await _teams.GetTeamNameAsync(match.AwayTeamId, cancellationToken) ?? string.Empty;
        var kickOff = TimeZoneInfo.ConvertTimeFromUtc(match.ScheduledStartUtc, _clock.CairoTimeZone).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var (teamId, opponent) in new[] { (match.HomeTeamId, away), (match.AwayTeamId, home) })
        {
            if (await _teams.GetCaptainPlayerIdAsync(teamId, cancellationToken) is not { } captain || captain == Guid.Empty)
            {
                continue;
            }

            await _notifications.PublishAsync(
                new NotificationRequest(
                    captain,
                    type,
                    new Dictionary<string, string>
                    {
                        ["opponentTeam"] = opponent,
                        ["venueName"] = match.VenueName ?? string.Empty,
                        ["matchDate"] = kickOff,
                        ["matchId"] = match.Id.ToString("D")
                    },
                    $"{type}:{match.Id}:{captain}"),
                cancellationToken);
        }
    }
}
