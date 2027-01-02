using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Stories.RemoveTeamStory;

public sealed class RemoveTeamStoryHandler : ICommandHandler<RemoveTeamStoryCommand, Result<Guid>>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;

    public RemoveTeamStoryHandler(ITeamsDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<Result<Guid>> HandleAsync(RemoveTeamStoryCommand command, CancellationToken cancellationToken = default)
    {
        var story = await _dbContext.TeamStories.FirstOrDefaultAsync(
            item => item.Id == command.StoryId && item.TeamId == command.TeamId && item.ExpiresAtUtc > _clock.UtcNow,
            cancellationToken);
        if (story is null)
        {
            return Result.Failure<Guid>(TeamErrors.TeamStoryNotFound);
        }

        var member = await _dbContext.TeamMembers.AsNoTracking().FirstOrDefaultAsync(
            item => item.TeamId == command.TeamId && item.PlayerId == command.RequestingPlayerId && item.IsActive,
            cancellationToken);
        if (member is null || member.Role != TeamRole.Captain && member.Role != TeamRole.ViceCaptain && story.CreatedByPlayerId != command.RequestingPlayerId)
        {
            return Result.Failure<Guid>(TeamErrors.NotAuthorizedToManageRoster);
        }

        story.Remove(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(story.MediaId);
    }
}
