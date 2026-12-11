using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Application.Challenges.GetAllChallenges;

public sealed record GetAllChallengesQuery(
    ChallengeStatus? Status = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedList<GlobalChallengeDto>>>;
