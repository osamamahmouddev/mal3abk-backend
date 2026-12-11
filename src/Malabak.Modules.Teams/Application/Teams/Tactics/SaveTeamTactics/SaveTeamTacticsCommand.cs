using Malabak.SharedKernel;
using Malabak.Modules.Teams.Application.Common;

namespace Malabak.Modules.Teams.Application.Teams.Tactics.SaveTeamTactics;

public sealed record SaveTeamTacticsCommand(
    Guid TeamId,
    Guid CallerPlayerId,
    int PlayersPerSide,
    string FormationName,
    IReadOnlyList<Guid?> Slots) : ICommand<Result<TeamTacticsDto>>;
