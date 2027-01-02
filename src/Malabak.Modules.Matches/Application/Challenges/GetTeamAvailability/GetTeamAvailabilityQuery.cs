using Malabak.Modules.Matches.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Application.Challenges.GetTeamAvailability;

public sealed record GetTeamAvailabilityQuery(
    Guid TeamId,
    Guid CallerTeamId,
    Guid CallerPlayerId,
    DateTime FromUtc,
    DateTime ToUtc,
    int DurationMinutes) : IQuery<Result<TeamAvailabilityDto>>;
