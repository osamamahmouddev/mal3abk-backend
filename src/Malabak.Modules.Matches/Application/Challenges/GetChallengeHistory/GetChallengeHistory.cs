using Malabak.Modules.Matches.Application.Common;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Challenges.GetChallengeHistory;

public sealed record GetChallengeHistoryQuery(
    Guid ChallengeId,
    Guid CallerPlayerId) : IQuery<Result<IReadOnlyList<ChallengeEventDto>>>;

public sealed class GetChallengeHistoryHandler
    : IQueryHandler<GetChallengeHistoryQuery, Result<IReadOnlyList<ChallengeEventDto>>>
{
    private readonly IMatchesDbContext _db;
    private readonly ITeamCaptaincyChecker _captaincy;

    public GetChallengeHistoryHandler(IMatchesDbContext db, ITeamCaptaincyChecker captaincy)
    {
        _db = db;
        _captaincy = captaincy;
    }

    public async Task<Result<IReadOnlyList<ChallengeEventDto>>> HandleAsync(
        GetChallengeHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var challenge = await _db.TeamChallenges
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == query.ChallengeId, cancellationToken);
        if (challenge is null)
        {
            return Result.Failure<IReadOnlyList<ChallengeEventDto>>(Domain.ChallengeErrors.NotFound);
        }

        var isChallengerCaptain = await _captaincy.IsCaptainOrViceCaptainAsync(
            challenge.ChallengerTeamId, query.CallerPlayerId, cancellationToken);
        var isChallengedCaptain = await _captaincy.IsCaptainOrViceCaptainAsync(
            challenge.ChallengedTeamId, query.CallerPlayerId, cancellationToken);
        if (!isChallengerCaptain && !isChallengedCaptain)
        {
            return Result.Failure<IReadOnlyList<ChallengeEventDto>>(Domain.ChallengeErrors.NotAuthorizedCaptain);
        }

        var events = await _db.ChallengeEvents
            .AsNoTracking()
            .Where(x => x.ChallengeId == query.ChallengeId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        // Challenges created before the history table was introduced still get
        // a truthful initial event instead of an empty timeline.
        if (events.Count == 0)
        {
            var challengerName = await _captaincy.GetTeamNameAsync(
                challenge.ChallengerTeamId,
                cancellationToken);
            return Result.Success<IReadOnlyList<ChallengeEventDto>>([
                new ChallengeEventDto(
                    Guid.Empty,
                    "sent",
                    challenge.ChallengerTeamId,
                    challengerName,
                    challenge.ProposedDateUtc,
                    null,
                    challenge.CreatedAtUtc)
            ]);
        }

        var teamIds = events
            .Where(x => x.ActorTeamId.HasValue)
            .Select(x => x.ActorTeamId!.Value)
            .Distinct()
            .ToArray();
        var names = new Dictionary<Guid, string>();
        foreach (var teamId in teamIds)
        {
            names[teamId] = await _captaincy.GetTeamNameAsync(teamId, cancellationToken) ?? "فريق";
        }

        return Result.Success<IReadOnlyList<ChallengeEventDto>>(events.Select(x => new ChallengeEventDto(
            x.Id,
            x.EventType,
            x.ActorTeamId,
            x.ActorTeamId is { } actorTeamId && names.TryGetValue(actorTeamId, out var name) ? name : null,
            x.ProposedDateUtc,
            x.Reason,
            x.CreatedAtUtc)).ToList());
    }
}
