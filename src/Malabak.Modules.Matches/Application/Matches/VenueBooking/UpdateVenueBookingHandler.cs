using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Matches.VenueBooking;

/// <summary>
/// Any member of either team (not only the captains) can say the pitch outside Malabak is booked, since whoever called
/// the venue is the one who knows. The captains of both teams hear about it, except the member who did it.
/// </summary>
public sealed class UpdateVenueBookingHandler : ICommandHandler<UpdateVenueBookingCommand, Result<MatchDto>>
{
    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;
    private readonly ITeamMembershipChecker _membership;
    private readonly INotificationPublisher _notificationPublisher;
    private readonly IClock _clock;
    private readonly ITimeZoneProvider _timeZone;

    public UpdateVenueBookingHandler(
        IMatchesDbContext dbContext,
        ITeamCaptaincyChecker captaincyChecker,
        ITeamMembershipChecker membership,
        INotificationPublisher notificationPublisher,
        IClock clock,
        ITimeZoneProvider? timeZone = null)
    {
        _dbContext = dbContext;
        _captaincyChecker = captaincyChecker;
        _membership = membership;
        _notificationPublisher = notificationPublisher;
        _clock = clock;
        _timeZone = timeZone ?? new CairoTimeZoneProvider(clock);
    }

    public async Task<Result<MatchDto>> HandleAsync(UpdateVenueBookingCommand command, CancellationToken cancellationToken = default)
    {
        if (!await _membership.IsActiveMemberAsync(command.TeamId, command.CallerPlayerId, cancellationToken))
        {
            return Result.Failure<MatchDto>(ExternalVenueErrors.NotTeamMember);
        }

        var match = await _dbContext.Matches.FirstOrDefaultAsync(m => m.Id == command.MatchId, cancellationToken);
        if (match is null)
        {
            return Result.Failure<MatchDto>(MatchErrors.NotFound);
        }

        var result = command.Booked
            ? match.ConfirmVenueBooking(command.TeamId, command.CallerPlayerId, _clock.UtcNow)
            : match.ReopenVenueBooking(command.TeamId, _clock.UtcNow);
        if (result.IsFailure)
        {
            return Result.Failure<MatchDto>(result.Error);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var homeTeamName = await _captaincyChecker.GetTeamNameAsync(match.HomeTeamId, cancellationToken) ?? "Home Team";
        var awayTeamName = await _captaincyChecker.GetTeamNameAsync(match.AwayTeamId, cancellationToken) ?? "Away Team";
        var teamName = command.TeamId == match.HomeTeamId ? homeTeamName : awayTeamName;
        var kickOff = _timeZone.ConvertToCairo(match.ScheduledStartUtc).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        var type = command.Booked ? NotificationTypes.MatchVenueBooked : NotificationTypes.MatchVenueBookingReopened;
        var stamp = match.VenueBookedAtUtc ?? _clock.UtcNow;

        foreach (var teamId in new[] { match.HomeTeamId, match.AwayTeamId })
        {
            var captainId = await _captaincyChecker.GetCaptainPlayerIdAsync(teamId, cancellationToken);
            if (captainId is not { } recipient || recipient == Guid.Empty || recipient == command.CallerPlayerId)
            {
                continue;
            }

            await _notificationPublisher.PublishAsync(
                new NotificationRequest(
                    recipient,
                    type,
                    new Dictionary<string, string>
                    {
                        ["teamName"] = teamName,
                        ["venueName"] = match.VenueName ?? string.Empty,
                        ["matchDate"] = kickOff,
                        ["matchId"] = match.Id.ToString("D")
                    },
                    $"{type}:{match.Id}:{recipient}:{stamp:yyyyMMddHHmmss}"),
                cancellationToken);
        }

        return Result.Success(MatchMapper.ToDto(match, homeTeamName, awayTeamName, showVenueContact: true));
    }
}
