using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Following.UnfollowTeam;

public sealed class UnfollowTeamHandler : ICommandHandler<UnfollowTeamCommand, Result>
{
    private readonly ITeamsDbContext _dbContext;

    public UnfollowTeamHandler(ITeamsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result> HandleAsync(UnfollowTeamCommand command, CancellationToken cancellationToken = default)
    {
        var sourceTeamIds = await _dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.PlayerId == command.RequestingPlayerId && member.IsActive)
            .Select(member => member.TeamId)
            .Distinct()
            .ToArrayAsync(cancellationToken);

        var follows = await _dbContext.TeamFollows
            .Where(item => sourceTeamIds.Contains(item.SourceTeamId) && item.TargetTeamId == command.TargetTeamId)
            .ToListAsync(cancellationToken);
        if (follows.Count == 0)
        {
            return Result.Success();
        }

        _dbContext.TeamFollows.RemoveRange(follows);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
