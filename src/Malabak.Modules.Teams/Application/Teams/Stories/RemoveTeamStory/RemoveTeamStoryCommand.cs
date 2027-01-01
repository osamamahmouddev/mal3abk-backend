using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Stories.RemoveTeamStory;

public sealed record RemoveTeamStoryCommand(Guid TeamId, Guid StoryId, Guid RequestingPlayerId) : ICommand<Result<Guid>>;
