using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Application.Teams.Stories;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Stories.CreateTeamStory;

public sealed class CreateTeamStoryHandler : ICommandHandler<CreateTeamStoryCommand, Result<TeamStoryDto>>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;

    public CreateTeamStoryHandler(ITeamsDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<Result<TeamStoryDto>> HandleAsync(CreateTeamStoryCommand command, CancellationToken cancellationToken = default)
    {
        var team = await _dbContext.Teams.AsNoTracking()
            .Where(item => item.Id == command.TeamId && item.IsPublic && !item.IsDeleted)
            .Select(item => new { item.Id, item.Name, item.LogoUrl })
            .FirstOrDefaultAsync(cancellationToken);
        if (team is null)
        {
            return Result.Failure<TeamStoryDto>(TeamErrors.NotFound);
        }

        var isLeader = await _dbContext.TeamMembers.AsNoTracking().AnyAsync(
            member => member.TeamId == command.TeamId && member.PlayerId == command.RequestingPlayerId && member.IsActive &&
                (member.Role == TeamRole.Captain || member.Role == TeamRole.ViceCaptain),
            cancellationToken);
        if (!isLeader)
        {
            return Result.Failure<TeamStoryDto>(TeamErrors.NotCaptainOrViceCaptain);
        }

        var nowUtc = _clock.UtcNow;
        var alreadyAttached = await _dbContext.TeamStories.AnyAsync(
            story => story.MediaId == command.MediaId && story.ExpiresAtUtc > nowUtc,
            cancellationToken);
        if (alreadyAttached)
        {
            return Result.Failure<TeamStoryDto>(TeamErrors.TeamStoryMediaAlreadyUsed);
        }

        var story = TeamStory.Create(command.TeamId, command.MediaId, command.RequestingPlayerId, nowUtc);
        _dbContext.TeamStories.Add(story);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new TeamStoryDto(
            story.Id,
            team.Id,
            team.Name,
            team.LogoUrl,
            story.MediaId,
            $"/api/v1/media/{story.MediaId:D}/large",
            story.CreatedAtUtc,
            story.ExpiresAtUtc));
    }
}
