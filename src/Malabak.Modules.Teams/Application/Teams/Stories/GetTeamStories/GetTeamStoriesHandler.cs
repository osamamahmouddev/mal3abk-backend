using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.Teams.Stories;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Stories.GetTeamStories;

public sealed class GetTeamStoriesHandler : IQueryHandler<GetTeamStoriesQuery, Result<PagedList<TeamStoryDto>>>
{
    private const int _maxPageSize = 50;
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;

    public GetTeamStoriesHandler(ITeamsDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<Result<PagedList<TeamStoryDto>>> HandleAsync(GetTeamStoriesQuery query, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, _maxPageSize);
        var nowUtc = _clock.UtcNow;
        var storiesQuery = from story in _dbContext.TeamStories.AsNoTracking()
                           join team in _dbContext.Teams.AsNoTracking() on story.TeamId equals team.Id
                           where story.ExpiresAtUtc > nowUtc && !team.IsDeleted && team.IsPublic &&
                               (!query.TeamId.HasValue || story.TeamId == query.TeamId.Value)
                           orderby story.CreatedAtUtc descending, story.Id
                           select new { Story = story, team.Name, team.LogoUrl };

        var totalCount = await storiesQuery.CountAsync(cancellationToken);
        var entries = await storiesQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var items = entries.Select(entry => new TeamStoryDto(
            entry.Story.Id,
            entry.Story.TeamId,
            entry.Name,
            entry.LogoUrl,
            entry.Story.MediaId,
            $"/api/v1/media/{entry.Story.MediaId:D}/large",
            entry.Story.CreatedAtUtc,
            entry.Story.ExpiresAtUtc)).ToArray();

        return Result.Success(new PagedList<TeamStoryDto>(items, totalCount, page, pageSize));
    }
}
