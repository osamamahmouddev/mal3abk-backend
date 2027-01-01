using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Following.UnfollowTeam;

public sealed record UnfollowTeamCommand(Guid TargetTeamId, Guid RequestingPlayerId) : ICommand<Result>;
