using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Following.FollowTeam;

public sealed record FollowTeamCommand(Guid TargetTeamId, Guid RequestingPlayerId) : ICommand<Result>;
