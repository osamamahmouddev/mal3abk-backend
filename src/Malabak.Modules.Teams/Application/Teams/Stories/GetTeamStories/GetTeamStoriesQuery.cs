using Malabak.Modules.Teams.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Stories.GetTeamStories;

public sealed record GetTeamStoriesQuery(Guid? TeamId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedList<Teams.Stories.TeamStoryDto>>>;
