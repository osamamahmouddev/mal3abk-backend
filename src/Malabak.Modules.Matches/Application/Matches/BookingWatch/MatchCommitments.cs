using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Matches.BookingWatch;

/// <summary>
/// What a team does about a match it agreed to when the plan breaks: move to another hour when theirs was taken at the
/// venue, and how its record of withdrawals and unbooked matches reads.
/// </summary>
public sealed class MatchCommitments
{
    public const int ReliabilityDays = 90;

    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _teams;
    private readonly INotificationPublisher _notifications;
    private readonly IClock _clock;

    public MatchCommitments(IMatchesDbContext dbContext, ITeamCaptaincyChecker teams, INotificationPublisher notifications, IClock clock)
    {
        _dbContext = dbContext;
        _teams = teams;
        _notifications = notifications;
        _clock = clock;
    }

    /// <summary>
    /// The match's hour was booked by someone else: the captain proposes another hour at the same venue as a new challenge
    /// to the other team, and this match is called off for nobody.
    /// </summary>
    public async Task<Result<TeamChallengeDto>> ProposeNewTimeAsync(
        Guid matchId, Guid teamId, Guid callerPlayerId, ProposeNewMatchTimeRequest request, CancellationToken cancellationToken = default)
    {
        if (!await _teams.IsCaptainOrViceCaptainAsync(teamId, callerPlayerId, cancellationToken))
        {
            return Result.Failure<TeamChallengeDto>(MatchErrors.NotAuthorizedCaptain);
        }

        var match = await _dbContext.Matches.FirstOrDefaultAsync(m => m.Id == matchId, cancellationToken);
        if (match is null)
        {
            return Result.Failure<TeamChallengeDto>(MatchErrors.NotFound);
        }

        var now = _clock.UtcNow;
        var otherTeam = teamId == match.HomeTeamId ? match.AwayTeamId : match.HomeTeamId;
        var duration = Math.Clamp(request.DurationMinutes ?? match.DurationMinutes, TeamChallenge.MinDurationMinutes, TeamChallenge.MaxDurationMinutes);
        var challenge = TeamChallenge.Create(
            Guid.NewGuid(), teamId, otherTeam, callerPlayerId, request.NewStartUtc, now, duration,
            request.PitchId ?? match.PitchId, match.VenueId, match.VenueName, match.Notes, match.ExternalVenue);
        if (challenge.IsFailure)
        {
            return Result.Failure<TeamChallengeDto>(challenge.Error);
        }

        var cancelled = match.CancelForNewTime(teamId, now);
        if (cancelled.IsFailure)
        {
            return Result.Failure<TeamChallengeDto>(cancelled.Error);
        }

        _dbContext.TeamChallenges.Add(challenge.Value);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var myName = await _teams.GetTeamNameAsync(teamId, cancellationToken) ?? string.Empty;
        var otherName = await _teams.GetTeamNameAsync(otherTeam, cancellationToken) ?? string.Empty;
        if (await _teams.GetCaptainPlayerIdAsync(otherTeam, cancellationToken) is { } captain && captain != Guid.Empty)
        {
            await _notifications.PublishAsync(
                new NotificationRequest(
                    captain,
                    NotificationTypes.TeamChallengeReceived,
                    new Dictionary<string, string>
                    {
                        ["teamName"] = myName,
                        ["teamId"] = teamId.ToString("D"),
                        ["challengeId"] = challenge.Value.Id.ToString("D")
                    },
                    $"challenge:{challenge.Value.Id}"),
                cancellationToken);
        }

        return Result.Success(ChallengeMapper.ToDto(challenge.Value, myName, otherName, teamId));
    }

    /// <summary>The team's record over the last <see cref="ReliabilityDays"/> days.</summary>
    public async Task<TeamReliabilityDto> GetReliabilityAsync(Guid teamId, CancellationToken cancellationToken = default)
    {
        var since = _clock.UtcNow.AddDays(-ReliabilityDays);
        var rows = await _dbContext.Matches.AsNoTracking()
            .Where(m => (m.HomeTeamId == teamId || m.AwayTeamId == teamId) && m.ScheduledStartUtc >= since)
            .Select(m => new { m.Status, m.CancellationKind, m.CancelledByTeamId })
            .ToListAsync(cancellationToken);

        return new TeamReliabilityDto(
            teamId,
            ReliabilityDays,
            rows.Count(r => r.Status == MatchStatus.Completed),
            rows.Count(r => r.CancellationKind == MatchCancellationKind.TeamWithdrew && r.CancelledByTeamId == teamId),
            rows.Count(r => r.CancellationKind == MatchCancellationKind.LateWithdrawal && r.CancelledByTeamId == teamId),
            rows.Count(r => r.CancellationKind == MatchCancellationKind.NotBooked));
    }
}
