using Malabak.Modules.Teams.Application.Teams.Stories;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Stories.CreateTeamStory;

public sealed record CreateTeamStoryCommand(Guid TeamId, Guid MediaId, Guid RequestingPlayerId)
    : ICommand<Result<TeamStoryDto>>;
