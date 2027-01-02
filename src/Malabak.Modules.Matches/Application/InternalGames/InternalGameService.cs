using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.InternalGames;

/// <summary>Resource-authorized internal game operations; the aggregate owns all state transitions.</summary>
public sealed class InternalGameService(
    IMatchesDbContext db, ITeamMembershipChecker membership, ITeamCaptaincyChecker captaincy,
    IUserAccountsContract accounts, IClock clock)
{
    public async Task<Result<InternalGameDto>> CreateAsync(Guid teamId, Guid actorId, InternalGameInput input, CancellationToken ct)
    {
        if (!await IsLeaderAsync(teamId, actorId, ct)) return Result.Failure<InternalGameDto>(InternalGameErrors.Forbidden);
        var created = InternalGame.Create(teamId, actorId, input.Title, input.Location, input.StartsAtUtc,
            input.ResponseDeadlineUtc, input.DurationMinutes, input.PlayersPerSide, clock.UtcNow);
        if (created.IsFailure) return Result.Failure<InternalGameDto>(created.Error);
        db.InternalGames.Add(created.Value);
        return await SaveAsync(created.Value, actorId, false, ct);
    }

    public async Task<Result<InternalGamePage>> ListAsync(Guid teamId, Guid actorId, int page, int pageSize, bool admin, CancellationToken ct)
    {
        if (!admin && !await membership.IsActiveMemberAsync(teamId, actorId, ct))
            return Result.Failure<InternalGamePage>(InternalGameErrors.Forbidden);
        page = Math.Clamp(page, 1, 100000); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = db.InternalGames.AsNoTracking().Where(x => x.TeamId == teamId);
        var count = await query.CountAsync(ct);
        var games = await query.Include(x => x.Participants).OrderByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var active = (await membership.GetActiveMemberPlayerIdsAsync(teamId, ct)).ToHashSet();
        var leader = !admin && await IsLeaderAsync(teamId, actorId, ct);
        var items = games.Select(x => Map(x, active, actorId, leader, admin, new Dictionary<Guid, PublicUserProfileSummary>())).ToList();
        return new InternalGamePage(items, count, page, pageSize);
    }

    public async Task<Result<InternalGameDto>> GetAsync(Guid id, Guid actorId, bool admin, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, actorId, false, admin, ct);
        if (loaded.IsFailure) return Result.Failure<InternalGameDto>(loaded.Error);
        return await DescribeAsync(loaded.Value, actorId, admin, ct);
    }

    public async Task<Result<InternalGameDto>> UpdateAsync(Guid id, Guid actorId, InternalGameUpdate input, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, actorId, true, false, ct);
        if (loaded.IsFailure) return Result.Failure<InternalGameDto>(loaded.Error);
        var game = loaded.Value;
        if (game.Version != input.Version) return Result.Failure<InternalGameDto>(InternalGameErrors.Stale);
        var result = game.Update(input.Title, input.Location, input.StartsAtUtc, input.ResponseDeadlineUtc,
            input.DurationMinutes, input.PlayersPerSide, clock.UtcNow);
        return result.IsFailure ? Result.Failure<InternalGameDto>(result.Error) : await SaveAsync(game, actorId, false, ct);
    }

    public async Task<Result<InternalGameDto>> RespondAsync(Guid id, Guid actorId, InternalGameAttendanceRequest input, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, actorId, false, false, ct);
        if (loaded.IsFailure) return Result.Failure<InternalGameDto>(loaded.Error);
        var game = loaded.Value;
        if (game.Version != input.Version) return Result.Failure<InternalGameDto>(InternalGameErrors.Stale);
        var result = game.Respond(actorId, input.Status, clock.UtcNow);
        return result.IsFailure ? Result.Failure<InternalGameDto>(result.Error) : await SaveAsync(game, actorId, false, ct);
    }

    public async Task<Result<InternalGameDto>> SetSquadsAsync(Guid id, Guid actorId, InternalGameSquadsRequest input, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, actorId, true, false, ct);
        if (loaded.IsFailure) return Result.Failure<InternalGameDto>(loaded.Error);
        var game = loaded.Value;
        if (game.Version != input.Version) return Result.Failure<InternalGameDto>(InternalGameErrors.Stale);
        if (input.Assignments is null || input.Assignments.Count > 100 || input.Assignments.Any(x => x is null) || input.Assignments.Select(x => x.PlayerId).Distinct().Count() != input.Assignments.Count)
            return Result.Failure<InternalGameDto>(InternalGameErrors.InvalidSquads);
        var active = (await membership.GetActiveMemberPlayerIdsAsync(game.TeamId, ct)).ToHashSet();
        var result = game.SetSquads(input.Assignments.ToDictionary(x => x.PlayerId, x => (x.Side, x.PositionIndex)), active, clock.UtcNow);
        if (result.IsFailure) return Result.Failure<InternalGameDto>(result.Error);
        game.ReconcileMembers(active, clock.UtcNow);
        return await SaveAsync(game, actorId, false, ct);
    }

    public async Task<Result<InternalGameDto>> FinalizeAsync(Guid id, Guid actorId, long version, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, actorId, true, false, ct);
        if (loaded.IsFailure) return Result.Failure<InternalGameDto>(loaded.Error);
        var game = loaded.Value;
        if (game.Version != version) return Result.Failure<InternalGameDto>(InternalGameErrors.Stale);
        var active = (await membership.GetActiveMemberPlayerIdsAsync(game.TeamId, ct)).ToHashSet();
        game.ReconcileMembers(active, clock.UtcNow);
        var result = game.FinalizeSquads(active, clock.UtcNow);
        return result.IsFailure ? Result.Failure<InternalGameDto>(result.Error) : await SaveAsync(game, actorId, false, ct);
    }

    public async Task<Result<InternalGameDto>> CancelAsync(Guid id, Guid actorId, InternalGameActionRequest input, bool admin, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, actorId, true, admin, ct);
        if (loaded.IsFailure) return Result.Failure<InternalGameDto>(loaded.Error);
        var game = loaded.Value;
        if (game.Version != input.Version) return Result.Failure<InternalGameDto>(InternalGameErrors.Stale);
        if (!admin && !game.CanManage(clock.UtcNow)) return Result.Failure<InternalGameDto>(InternalGameErrors.Closed);
        var result = game.Cancel(input.Reason ?? string.Empty, clock.UtcNow);
        return result.IsFailure ? Result.Failure<InternalGameDto>(result.Error) : await SaveAsync(game, actorId, admin, ct);
    }

    private async Task<bool> IsLeaderAsync(Guid teamId, Guid actorId, CancellationToken ct) =>
        await membership.IsActiveMemberAsync(teamId, actorId, ct) && await captaincy.IsCaptainOrViceCaptainAsync(teamId, actorId, ct);

    private async Task<Result<InternalGame>> LoadAsync(Guid id, Guid actorId, bool manage, bool admin, CancellationToken ct)
    {
        var game = await db.InternalGames.Include(x => x.Participants).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (game is null) return Result.Failure<InternalGame>(InternalGameErrors.NotFound);
        if (!admin && (!await membership.IsActiveMemberAsync(game.TeamId, actorId, ct) ||
            (manage && !await captaincy.IsCaptainOrViceCaptainAsync(game.TeamId, actorId, ct))))
            return Result.Failure<InternalGame>(InternalGameErrors.Forbidden);
        return game;
    }

    private async Task<Result<InternalGameDto>> SaveAsync(InternalGame game, Guid actorId, bool admin, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Result.Failure<InternalGameDto>(InternalGameErrors.Stale); }
        return await DescribeAsync(game, actorId, admin, ct);
    }

    private async Task<InternalGameDto> DescribeAsync(InternalGame game, Guid actorId, bool admin, CancellationToken ct)
    {
        var active = (await membership.GetActiveMemberPlayerIdsAsync(game.TeamId, ct)).ToHashSet();
        var profiles = await accounts.GetPublicProfilesAsync(active.ToArray(), ct);
        var leader = !admin && await IsLeaderAsync(game.TeamId, actorId, ct);
        return Map(game, active, actorId, leader, admin, profiles);
    }

    private InternalGameDto Map(InternalGame game, IReadOnlySet<Guid> active, Guid actorId, bool leader, bool admin,
        IReadOnlyDictionary<Guid, PublicUserProfileSummary> profiles)
    {
        var complete = game.HasCompleteSquads(active);
        var status = game.Status == InternalGameStatus.Finalized && !complete ? InternalGameStatus.Open : game.Status;
        if (status != InternalGameStatus.Cancelled && clock.UtcNow >= game.StartsAtUtc.AddMinutes(game.DurationMinutes))
            status = InternalGameStatus.Completed;
        var participants = active.Order().Select(id =>
        {
            var row = game.Participants.FirstOrDefault(x => x.PlayerId == id);
            return new InternalGameParticipantDto(id, profiles.GetValueOrDefault(id)?.FullName ?? "", profiles.GetValueOrDefault(id)?.AvatarUrl, id == actorId,
                row?.Attendance, row?.Side, row?.PositionIndex);
        }).ToList();
        var canManage = leader && game.CanManage(clock.UtcNow);
        return new InternalGameDto(game.Id, game.TeamId, game.Title, game.Location, game.StartsAtUtc, game.ResponseDeadlineUtc,
            game.DurationMinutes, game.PlayersPerSide, status, game.Version, game.CancellationReason, canManage,
            !admin && active.Contains(actorId) && game.CanManage(clock.UtcNow) && clock.UtcNow < game.ResponseDeadlineUtc,
            canManage && complete, (admin || canManage) && status is not (InternalGameStatus.Cancelled or InternalGameStatus.Completed), participants);
    }
}
