using Malabak.Modules.Teams.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Following.GetMyFollowedTeams;

public sealed record GetMyFollowedTeamsQuery(Guid RequestingPlayerId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedList<TeamFollowedDto>>>;
