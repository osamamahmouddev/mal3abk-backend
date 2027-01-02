namespace Malabak.SharedKernel.Contracts;

/// <summary>Checks accepted challenge participation without crossing module persistence boundaries.</summary>
public interface ITeamChallengeParticipationReader
{
    Task<bool> IsAcceptedChallengeBetweenTeamsAsync(
        Guid challengeId,
        Guid firstTeamId,
        Guid secondTeamId,
        CancellationToken cancellationToken = default);
}
