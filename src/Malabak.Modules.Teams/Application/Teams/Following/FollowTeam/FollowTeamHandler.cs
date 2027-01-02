using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Following.FollowTeam;

public sealed class FollowTeamHandler : ICommandHandler<FollowTeamCommand, Result>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;

    public FollowTeamHandler(ITeamsDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<Result> HandleAsync(FollowTeamCommand command, CancellationToken cancellationToken = default)
    {
        var sourceTeamIds = await _dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.PlayerId == command.RequestingPlayerId && member.IsActive)
            .Select(member => member.TeamId)
            .Distinct()
            .ToArrayAsync(cancellationToken);

        var targetIsPublic = await _dbContext.Teams
            .AsNoTracking()
            .AnyAsync(team => team.Id == command.TargetTeamId && team.IsPublic && !team.IsDeleted, cancellationToken);
        if (!targetIsPublic)
        {
            return Result.Failure(TeamErrors.NotFound);
        }

        var eligibleSourceTeamIds = sourceTeamIds.Where(id => id != command.TargetTeamId).ToArray();
        if (eligibleSourceTeamIds.Length == 0)
        {
            return Result.Failure(TeamErrors.CannotFollowSelf);
        }

        // Unfollow is a soft-delete. Include those rows so a later follow can
        // restore the existing relationship instead of violating the unique
        // source/target index with a second row.
        var existingFollows = await _dbContext.TeamFollows
            .IgnoreQueryFilters()
            .Where(follow => eligibleSourceTeamIds.Contains(follow.SourceTeamId) && follow.TargetTeamId == command.TargetTeamId)
            .ToListAsync(cancellationToken);
        var existingSourceTeamIds = existingFollows.Select(follow => follow.SourceTeamId).ToHashSet();
        var deletedFollows = existingFollows.Where(follow => follow.IsDeleted).ToArray();
        foreach (var deletedFollow in deletedFollows)
        {
            deletedFollow.Restore();
        }

        var newSourceTeamIds = eligibleSourceTeamIds.Where(id => !existingSourceTeamIds.Contains(id)).ToArray();
        if (newSourceTeamIds.Length == 0 && deletedFollows.Length == 0)
        {
            return Result.Success();
        }

        var nowUtc = _clock.UtcNow;
        foreach (var sourceTeamId in newSourceTeamIds)
        {
            var follow = TeamFollow.Create(sourceTeamId, command.TargetTeamId, nowUtc);
            if (follow.IsFailure)
            {
                return Result.Failure(follow.Error);
            }

            _dbContext.TeamFollows.Add(follow.Value);
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var persistedSourceTeamIds = await _dbContext.TeamFollows
                .AsNoTracking()
                .Where(follow => newSourceTeamIds.Contains(follow.SourceTeamId) && follow.TargetTeamId == command.TargetTeamId)
                .Select(follow => follow.SourceTeamId)
                .ToArrayAsync(cancellationToken);
            if (newSourceTeamIds.Any(sourceTeamId => !persistedSourceTeamIds.Contains(sourceTeamId)))
            {
                throw;
            }
        }
        return Result.Success();
    }
}
