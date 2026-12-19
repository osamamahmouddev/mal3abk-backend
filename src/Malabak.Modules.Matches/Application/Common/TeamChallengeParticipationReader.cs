using Malabak.SharedKernel.Contracts;
using Malabak.Modules.Matches.Domain;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Common;

public sealed class TeamChallengeParticipationReader : ITeamChallengeParticipationReader
{
    private readonly IMatchesDbContext _dbContext;

    public TeamChallengeParticipationReader(IMatchesDbContext dbContext) => _dbContext = dbContext;

    public Task<bool> IsAcceptedChallengeBetweenTeamsAsync(
        Guid challengeId,
        Guid firstTeamId,
        Guid secondTeamId,
        CancellationToken cancellationToken = default) =>
        _dbContext.TeamChallenges.AsNoTracking().AnyAsync(challenge =>
            challenge.Id == challengeId &&
            challenge.Status == ChallengeStatus.Accepted &&
            ((challenge.ChallengerTeamId == firstTeamId && challenge.ChallengedTeamId == secondTeamId) ||
             (challenge.ChallengerTeamId == secondTeamId && challenge.ChallengedTeamId == firstTeamId)),
            cancellationToken);
}
