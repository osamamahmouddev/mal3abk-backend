using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Matches.Attendance;

internal static class MatchAttendanceReader
{
    public static async Task<Result<(Match Match, IReadOnlySet<Guid> PlayerIds)>> LoadAsync(
        IMatchesDbContext db,
        ITeamMembershipChecker membership,
        Guid matchId,
        Guid playerId,
        CancellationToken cancellationToken)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == matchId, cancellationToken);
        if (match is null)
        {
            return Result.Failure<(Match, IReadOnlySet<Guid>)>(MatchErrors.NotFound);
        }

        var home = await membership.GetActiveMemberPlayerIdsAsync(match.HomeTeamId, cancellationToken);
        var away = await membership.GetActiveMemberPlayerIdsAsync(match.AwayTeamId, cancellationToken);
        var playerIds = home.Concat(away).ToHashSet();
        if (!playerIds.Contains(playerId))
        {
            return Result.Failure<(Match, IReadOnlySet<Guid>)>(Error.Forbidden("Match.AttendanceNotAllowed", "Only players from either team can manage match attendance."));
        }

        return Result.Success((match, (IReadOnlySet<Guid>)playerIds));
    }

    public static async Task<MatchAttendanceSummaryDto> BuildAsync(
        IMatchesDbContext db,
        IUserAccountsContract accounts,
        Match match,
        IReadOnlySet<Guid> playerIds,
        Guid viewerPlayerId,
        CancellationToken cancellationToken)
    {
        var rows = await db.MatchAttendance
            .AsNoTracking()
            .Where(x => x.MatchId == match.Id && playerIds.Contains(x.PlayerId))
            .OrderBy(x => x.Status)
            .ThenBy(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var profiles = rows.Count == 0
            ? new Dictionary<Guid, PublicUserProfileSummary>()
            : new Dictionary<Guid, PublicUserProfileSummary>(await accounts.GetPublicProfilesAsync(rows.Select(x => x.PlayerId).ToArray(), cancellationToken));

        var items = rows.Select(row => new MatchAttendanceDto(
            row.PlayerId,
            profiles.GetValueOrDefault(row.PlayerId)?.FullName ?? "لاعب",
            profiles.GetValueOrDefault(row.PlayerId)?.AvatarUrl,
            row.Status,
            row.UpdatedAtUtc ?? row.CreatedAtUtc)).ToList();

        return new MatchAttendanceSummaryDto(
            items,
            items.Count(x => x.Status == MatchAttendanceStatus.Going),
            items.Count(x => x.Status == MatchAttendanceStatus.Maybe),
            items.Count(x => x.Status == MatchAttendanceStatus.NotGoing),
            rows.FirstOrDefault(x => x.PlayerId == viewerPlayerId)?.Status);
    }
}

public sealed class GetMatchAttendanceHandler : IQueryHandler<GetMatchAttendanceQuery, Result<MatchAttendanceSummaryDto>>
{
    private readonly IMatchesDbContext _db;
    private readonly ITeamMembershipChecker _membership;
    private readonly IUserAccountsContract _accounts;

    public GetMatchAttendanceHandler(IMatchesDbContext db, ITeamMembershipChecker membership, IUserAccountsContract accounts)
    {
        _db = db;
        _membership = membership;
        _accounts = accounts;
    }

    public async Task<Result<MatchAttendanceSummaryDto>> HandleAsync(GetMatchAttendanceQuery query, CancellationToken cancellationToken = default)
    {
        var loaded = await MatchAttendanceReader.LoadAsync(_db, _membership, query.MatchId, query.PlayerId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result.Failure<MatchAttendanceSummaryDto>(loaded.Error);
        }

        var (match, playerIds) = loaded.Value;
        return Result.Success(await MatchAttendanceReader.BuildAsync(_db, _accounts, match, playerIds, query.PlayerId, cancellationToken));
    }
}

public sealed class UpdateMatchAttendanceHandler : ICommandHandler<UpdateMatchAttendanceCommand, Result<MatchAttendanceSummaryDto>>
{
    private readonly IMatchesDbContext _db;
    private readonly ITeamMembershipChecker _membership;
    private readonly IUserAccountsContract _accounts;
    private readonly IClock _clock;

    public UpdateMatchAttendanceHandler(
        IMatchesDbContext db,
        ITeamMembershipChecker membership,
        IUserAccountsContract accounts,
        IClock clock)
    {
        _db = db;
        _membership = membership;
        _accounts = accounts;
        _clock = clock;
    }

    public async Task<Result<MatchAttendanceSummaryDto>> HandleAsync(UpdateMatchAttendanceCommand command, CancellationToken cancellationToken = default)
    {
        var loaded = await MatchAttendanceReader.LoadAsync(_db, _membership, command.MatchId, command.PlayerId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result.Failure<MatchAttendanceSummaryDto>(loaded.Error);
        }

        var (match, playerIds) = loaded.Value;
        if (match.Status != MatchStatus.Scheduled || _clock.UtcNow >= match.ScheduledStartUtc)
        {
            return Result.Failure<MatchAttendanceSummaryDto>(MatchErrors.InvalidStatus);
        }

        if (!Enum.IsDefined(command.Status))
        {
            return Result.Failure<MatchAttendanceSummaryDto>(Error.Validation("Match.InvalidAttendanceStatus", "The attendance status is invalid."));
        }

        var row = await _db.MatchAttendance.FirstOrDefaultAsync(
            x => x.MatchId == command.MatchId && x.PlayerId == command.PlayerId,
            cancellationToken);
        if (row is null)
        {
            _db.MatchAttendance.Add(MatchAttendance.Create(command.MatchId, command.PlayerId, command.Status, _clock.UtcNow));
        }
        else
        {
            row.ChangeStatus(command.Status, _clock.UtcNow);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Result.Success(await MatchAttendanceReader.BuildAsync(_db, _accounts, match, playerIds, command.PlayerId, cancellationToken));
    }
}
