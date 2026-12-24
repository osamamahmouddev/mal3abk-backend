using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Challenges.GetChallengeById;

public sealed class GetChallengeByIdHandler : IQueryHandler<GetChallengeByIdQuery, Result<TeamChallengeDto>>
{
    private readonly IMatchesDbContext _dbContext;
    private readonly ITeamCaptaincyChecker _captaincyChecker;

    public GetChallengeByIdHandler(
        IMatchesDbContext dbContext,
        ITeamCaptaincyChecker captaincyChecker)
    {
        _dbContext = dbContext;
        _captaincyChecker = captaincyChecker;
    }

    public async Task<Result<TeamChallengeDto>> HandleAsync(GetChallengeByIdQuery query, CancellationToken cancellationToken = default)
    {
        var challenge = await _dbContext.TeamChallenges
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == query.ChallengeId, cancellationToken);

        if (challenge is null)
        {
            return Result.Failure<TeamChallengeDto>(ChallengeErrors.NotFound);
        }

        var isChallengerCaptain = await _captaincyChecker.IsCaptainOrViceCaptainAsync(challenge.ChallengerTeamId, query.CallerPlayerId, cancellationToken);
        var isChallengedCaptain = await _captaincyChecker.IsCaptainOrViceCaptainAsync(challenge.ChallengedTeamId, query.CallerPlayerId, cancellationToken);

        if (!isChallengerCaptain && !isChallengedCaptain)
        {
            return Result.Failure<TeamChallengeDto>(ChallengeErrors.NotAuthorizedCaptain);
        }

        var challengerName = await _captaincyChecker.GetTeamNameAsync(challenge.ChallengerTeamId, cancellationToken) ?? "Challenger Team";
        var challengedName = await _captaincyChecker.GetTeamNameAsync(challenge.ChallengedTeamId, cancellationToken) ?? "Challenged Team";

        var callerTeamId = isChallengerCaptain ? challenge.ChallengerTeamId : challenge.ChallengedTeamId;
        var match = challenge.MatchId is { } matchId
            ? await _dbContext.Matches.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == matchId, cancellationToken)
            : null;
        var isPitchBooked = match is not null && (
            match.BookingId is not null ||
            (match.VenueLatitude is not null &&
             match.VenueLongitude is not null &&
             match.VenuePhone is not null &&
             match.VenueBookingStatus == VenueBookingStatus.Confirmed));

        return Result.Success(ChallengeMapper.ToDto(
            challenge,
            challengerName,
            challengedName,
            callerTeamId,
            isPitchBooked));
    }
}
