using Malabak.Modules.Matches.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Application.Matches.GetMatchById;

public sealed record GetMatchByIdQuery(Guid MatchId, Guid? ViewerPlayerId = null) : IQuery<Result<MatchDto>>;
