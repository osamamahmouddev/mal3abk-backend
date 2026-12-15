using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Challenges.CancelChallenge;

public sealed class CancelChallengeHandler : ICommandHandler<CancelChallengeCommand, Result<TeamChallengeDto>>
{
    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;
    private readonly INotificationPublisher _notificationPublisher;
    private readonly IClock _clock;

    public CancelChallengeHandler(
        IMatchesDbContext dbContext,
        ITeamCaptaincyChecker captaincyChecker,
        INotificationPublisher notificationPublisher,
        IClock clock)
    {
        _dbContext = dbContext;
        _captaincyChecker = captaincyChecker;
        _notificationPublisher = notificationPublisher;
        _clock = clock;
    }

    public async Task<Result<TeamChallengeDto>> HandleAsync(
        CancelChallengeCommand command,
        CancellationToken cancellationToken = default)
    {
        var isCaptain = await _captaincyChecker.IsCaptainOrViceCaptainAsync(
            command.TeamId,
            command.CallerPlayerId,
            cancellationToken);
        if (!isCaptain)
        {
            return Result.Failure<TeamChallengeDto>(ChallengeErrors.NotAuthorizedCaptain);
        }

        var challenge = await _dbContext.TeamChallenges
            .FirstOrDefaultAsync(c => c.Id == command.ChallengeId, cancellationToken);
        if (challenge is null)
        {
            return Result.Failure<TeamChallengeDto>(ChallengeErrors.NotFound);
        }

        var cancelResult = challenge.Cancel(command.TeamId, command.CallerPlayerId, _clock.UtcNow);
        if (cancelResult.IsFailure)
        {
            return Result.Failure<TeamChallengeDto>(cancelResult.Error);
        }

        _dbContext.ChallengeEvents.Add(ChallengeEvent.Create(
            challenge.Id,
            "cancelled",
            command.TeamId,
            command.CallerPlayerId,
            _clock.UtcNow));

        await _dbContext.SaveChangesAsync(cancellationToken);

        var otherTeamId = command.TeamId == challenge.ChallengerTeamId
            ? challenge.ChallengedTeamId
            : challenge.ChallengerTeamId;
        var otherCaptainId = await _captaincyChecker.GetCaptainPlayerIdAsync(otherTeamId, cancellationToken);
        var cancellingTeamName = await _captaincyChecker.GetTeamNameAsync(command.TeamId, cancellationToken) ?? "Opponent Team";
        if (otherCaptainId is { } recipient && recipient != Guid.Empty)
        {
            await _notificationPublisher.PublishAsync(
                new NotificationRequest(
                    recipient,
                    NotificationTypes.TeamChallengeCancelled,
                    new Dictionary<string, string>
                    {
                        ["teamName"] = cancellingTeamName,
                        ["challengeId"] = challenge.Id.ToString("D"),
                        ["teamId"] = command.TeamId.ToString("D")
                    },
                    $"challenge-cancel:{challenge.Id}"),
                cancellationToken);
        }

        var challengerName = await _captaincyChecker.GetTeamNameAsync(challenge.ChallengerTeamId, cancellationToken);
        var challengedName = await _captaincyChecker.GetTeamNameAsync(challenge.ChallengedTeamId, cancellationToken);
        return Result.Success(ChallengeMapper.ToDto(
            challenge,
            challengerName,
            challengedName,
            command.TeamId));
    }
}
