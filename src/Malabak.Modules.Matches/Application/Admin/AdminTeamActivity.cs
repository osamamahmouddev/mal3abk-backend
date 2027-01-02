using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Admin;

public sealed record AdminTeamMatchItem(
    Guid Id,
    Guid? ChallengeId,
    Guid HomeTeamId,
    string HomeTeamName,
    Guid AwayTeamId,
    string AwayTeamName,
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    int DurationMinutes,
    string Status,
    string Outcome,
    int? HomeScore,
    int? AwayScore,
    string ResultStatus,
    string? VenueName,
    string VenueBookingStatus,
    Guid? BookingId,
    string CancellationKind,
    string? CancellationReason,
    DateTime CreatedAtUtc);

public sealed record AdminTeamChallengeItem(
    Guid Id,
    Guid ChallengerTeamId,
    string ChallengerTeamName,
    Guid ChallengedTeamId,
    string ChallengedTeamName,
    DateTime ProposedDateUtc,
    int ProposedDurationMinutes,
    string Status,
    string? ProposedVenueName,
    Guid? MatchId,
    Guid? BookingId,
    Guid CurrentTurnTeamId,
    DateTime? AcceptedAtUtc,
    DateTime? DeclinedAtUtc,
    string? DeclinedReason,
    string? Notes,
    DateTime CreatedAtUtc);

public sealed class AdminTeamActivityService
{
    public const int MaxPageSize = 50;

    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _teams;

    public AdminTeamActivityService(IMatchesDbContext dbContext, ITeamCaptaincyChecker teams)
    {
        _dbContext = dbContext;
        _teams = teams;
    }

    public async Task<Result<PagedList<AdminTeamMatchItem>>> GetMatchesAsync(
        Guid teamId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            return Result.Failure<PagedList<AdminTeamMatchItem>>(Error.Validation("AdminTeamActivity.InvalidFilter", "Invalid activity filter."));
        }

        var query = _dbContext.Matches.AsNoTracking()
            .Where(match => match.HomeTeamId == teamId || match.AwayTeamId == teamId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(match => match.ScheduledStartUtc)
            .ThenByDescending(match => match.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var names = await ResolveNamesAsync(rows.SelectMany(match => new[] { match.HomeTeamId, match.AwayTeamId }), cancellationToken);
        var items = rows.Select(match => new AdminTeamMatchItem(
            match.Id,
            match.ChallengeId,
            match.HomeTeamId,
            names.GetValueOrDefault(match.HomeTeamId) ?? "فريق غير معروف",
            match.AwayTeamId,
            names.GetValueOrDefault(match.AwayTeamId) ?? "فريق غير معروف",
            match.ScheduledStartUtc,
            match.ScheduledEndUtc,
            match.DurationMinutes,
            match.Status.ToString(),
            match.Outcome.ToString(),
            match.HomeScore,
            match.AwayScore,
            match.ResultStatus.ToString(),
            match.VenueName,
            match.VenueBookingStatus.ToString(),
            match.BookingId,
            match.CancellationKind.ToString(),
            match.CancellationReason,
            match.CreatedAtUtc)).ToList();

        return Result.Success(new PagedList<AdminTeamMatchItem>(items, total, page, pageSize));
    }

    public async Task<Result<PagedList<AdminTeamChallengeItem>>> GetChallengesAsync(
        Guid teamId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            return Result.Failure<PagedList<AdminTeamChallengeItem>>(Error.Validation("AdminTeamActivity.InvalidFilter", "Invalid activity filter."));
        }

        var query = _dbContext.TeamChallenges.AsNoTracking()
            .Where(challenge => challenge.ChallengerTeamId == teamId || challenge.ChallengedTeamId == teamId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(challenge => challenge.CreatedAtUtc)
            .ThenByDescending(challenge => challenge.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var names = await ResolveNamesAsync(rows.SelectMany(challenge => new[] { challenge.ChallengerTeamId, challenge.ChallengedTeamId }), cancellationToken);
        var items = rows.Select(challenge => new AdminTeamChallengeItem(
            challenge.Id,
            challenge.ChallengerTeamId,
            names.GetValueOrDefault(challenge.ChallengerTeamId) ?? "فريق غير معروف",
            challenge.ChallengedTeamId,
            names.GetValueOrDefault(challenge.ChallengedTeamId) ?? "فريق غير معروف",
            challenge.ProposedDateUtc,
            challenge.ProposedDurationMinutes,
            challenge.Status.ToString(),
            challenge.ProposedVenueName,
            challenge.MatchId,
            challenge.BookingId,
            challenge.CurrentTurnTeamId,
            challenge.AcceptedAtUtc,
            challenge.DeclinedAtUtc,
            challenge.DeclinedReason,
            challenge.Notes,
            challenge.CreatedAtUtc)).ToList();

        return Result.Success(new PagedList<AdminTeamChallengeItem>(items, total, page, pageSize));
    }

    private async Task<IReadOnlyDictionary<Guid, string>> ResolveNamesAsync(
        IEnumerable<Guid> teamIds,
        CancellationToken cancellationToken)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var teamId in teamIds.Distinct())
        {
            var name = await _teams.GetTeamNameAsync(teamId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(name))
            {
                names[teamId] = name;
            }
        }

        return names;
    }
}
