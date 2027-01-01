using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.Teams.Following.GetMyFollowedTeams;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Following.GetTeamFollowers;

public sealed record GetTeamFollowersQuery(
    Guid TeamId,
    Guid RequestingPlayerId,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedList<TeamFollowedDto>>>;
