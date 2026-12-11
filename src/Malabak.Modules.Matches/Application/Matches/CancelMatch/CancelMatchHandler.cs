using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Matches.CancelMatch;

public sealed class CancelMatchHandler : ICommandHandler<CancelMatchCommand, Result>
{
    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;
    private readonly INotificationPublisher _notificationPublisher;
    private readonly IClock _clock;

    public CancelMatchHandler(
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

    public async Task<Result> HandleAsync(CancelMatchCommand command, CancellationToken cancellationToken = default)
    {
        var isCaptain = await _captaincyChecker.IsCaptainOrViceCaptainAsync(command.CallerTeamId, command.CallerPlayerId, cancellationToken);
        if (!isCaptain)
        {
            return Result.Failure(MatchErrors.NotAuthorizedCaptain);
        }

        var match = await _dbContext.Matches
            .FirstOrDefaultAsync(m => m.Id == command.MatchId, cancellationToken);

        if (match is null)
        {
            return Result.Failure(MatchErrors.NotFound);
        }

        var cancelResult = match.Cancel(command.CallerTeamId, command.Reason, _clock.UtcNow);
        if (!cancelResult.IsSuccess)
        {
            return cancelResult;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var otherTeamId = command.CallerTeamId == match.HomeTeamId
            ? match.AwayTeamId
            : match.HomeTeamId;
        var otherCaptainId = await _captaincyChecker.GetCaptainPlayerIdAsync(
            otherTeamId,
            cancellationToken);
        if (otherCaptainId is { } recipient && recipient != Guid.Empty)
        {
            var cancellingTeamName = await _captaincyChecker.GetTeamNameAsync(
                command.CallerTeamId,
                cancellationToken) ?? "Opponent Team";
            await _notificationPublisher.PublishAsync(
                new NotificationRequest(
                    recipient,
                    NotificationTypes.MatchCancelled,
                    new Dictionary<string, string>
                    {
                        ["teamName"] = cancellingTeamName,
                        ["reason"] = string.IsNullOrWhiteSpace(command.Reason)
                            ? "No reason specified"
                            : command.Reason.Trim(),
                        ["matchId"] = match.Id.ToString("D"),
                        ["teamId"] = command.CallerTeamId.ToString("D")
                    },
                    $"match-cancel:{match.Id}"),
                cancellationToken);
        }

        return Result.Success();
    }
}
