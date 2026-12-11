using Malabak.Modules.Matches.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Application.Challenges.CancelChallenge;

public sealed record CancelChallengeCommand(
    Guid ChallengeId,
    Guid TeamId,
    Guid CallerPlayerId) : ICommand<Result<TeamChallengeDto>>;

public sealed record CancelChallengeRequest(Guid TeamId);
