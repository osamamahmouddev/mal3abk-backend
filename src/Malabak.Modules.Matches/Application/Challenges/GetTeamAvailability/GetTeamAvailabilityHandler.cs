using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Challenges.GetTeamAvailability;

public sealed class GetTeamAvailabilityHandler : IQueryHandler<GetTeamAvailabilityQuery, Result<TeamAvailabilityDto>>
{
    private const int _slotStepMinutes = 30;
    private const int _maxWindowDays = 31;

    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;

    public GetTeamAvailabilityHandler(
        IMatchesDbContext dbContext,
        ITeamCaptaincyChecker captaincyChecker)
    {
        _dbContext = dbContext;
        _captaincyChecker = captaincyChecker;
    }

    public async Task<Result<TeamAvailabilityDto>> HandleAsync(
        GetTeamAvailabilityQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.TeamId == Guid.Empty)
        {
            return Result.Failure<TeamAvailabilityDto>(Error.Validation(
                "TeamAvailability.InvalidTeam",
                "A valid team is required."));
        }

        if (query.CallerTeamId == Guid.Empty || query.CallerTeamId == query.TeamId || query.CallerPlayerId == Guid.Empty
            || !await _captaincyChecker.IsCaptainOrViceCaptainAsync(query.CallerTeamId, query.CallerPlayerId, cancellationToken))
        {
            return Result.Failure<TeamAvailabilityDto>(Error.Forbidden(
                "TeamAvailability.NotAuthorized",
                "Only a team captain or vice captain can view an opponent team's availability."));
        }

        if (query.DurationMinutes < TeamChallenge.MinDurationMinutes ||
            query.DurationMinutes > TeamChallenge.MaxDurationMinutes)
        {
            return Result.Failure<TeamAvailabilityDto>(ChallengeErrors.InvalidDuration);
        }

        var fromUtc = EnsureUtc(query.FromUtc);
        var toUtc = EnsureUtc(query.ToUtc);
        if (toUtc <= fromUtc || toUtc - fromUtc > TimeSpan.FromDays(_maxWindowDays))
        {
            return Result.Failure<TeamAvailabilityDto>(Error.Validation(
                "TeamAvailability.InvalidWindow",
                $"Availability must cover a positive window of no more than {_maxWindowDays} days."));
        }

        if (!await _captaincyChecker.CanBeChallengedAsync(query.TeamId, cancellationToken))
        {
            return Result.Failure<TeamAvailabilityDto>(ChallengeErrors.TargetNotOpenForChallenges);
        }

        var busyIntervals = await _dbContext.Matches
            .AsNoTracking()
            .Where(match =>
                (match.Status == MatchStatus.Scheduled || match.Status == MatchStatus.InProgress) &&
                (match.HomeTeamId == query.TeamId || match.AwayTeamId == query.TeamId) &&
                match.ScheduledStartUtc < toUtc &&
                fromUtc < match.ScheduledEndUtc)
            .OrderBy(match => match.ScheduledStartUtc)
            .Select(match => new TeamBusyIntervalDto(
                match.ScheduledStartUtc,
                match.ScheduledEndUtc,
                "match"))
            .ToListAsync(cancellationToken);

        var availableStarts = BuildAvailableStarts(
            fromUtc,
            toUtc,
            query.DurationMinutes,
            busyIntervals);

        return Result.Success(new TeamAvailabilityDto(
            query.TeamId,
            fromUtc,
            toUtc,
            query.DurationMinutes,
            busyIntervals,
            availableStarts));
    }

    private static IReadOnlyList<DateTime> BuildAvailableStarts(
        DateTime fromUtc,
        DateTime toUtc,
        int durationMinutes,
        IReadOnlyList<TeamBusyIntervalDto> busyIntervals)
    {
        var first = RoundUp(fromUtc, _slotStepMinutes);
        var duration = TimeSpan.FromMinutes(durationMinutes);
        var slots = new List<DateTime>();
        for (var start = first; start + duration <= toUtc; start = start.AddMinutes(_slotStepMinutes))
        {
            var end = start + duration;
            if (busyIntervals.All(busy => start >= busy.EndUtc || end <= busy.StartUtc))
            {
                slots.Add(start);
            }
        }

        return slots;
    }

    private static DateTime RoundUp(DateTime value, int minutes)
    {
        var utc = EnsureUtc(value);
        var remainder = utc.Minute % minutes;
        var rounded = utc.AddMinutes(remainder == 0 ? 0 : minutes - remainder);
        return new DateTime(rounded.Year, rounded.Month, rounded.Day, rounded.Hour, rounded.Minute, 0, DateTimeKind.Utc);
    }

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
