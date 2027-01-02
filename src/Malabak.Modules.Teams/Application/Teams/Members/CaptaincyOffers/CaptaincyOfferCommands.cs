using Malabak.Modules.Teams.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Members.CaptaincyOffers;

public sealed record CreateCaptaincyOfferCommand(Guid TeamId, Guid ToPlayerId, Guid FromPlayerId)
    : ICommand<Result<CaptaincyOfferDto>>;

public sealed record RespondCaptaincyOfferCommand(Guid TeamId, Guid OfferId, Guid PlayerId, bool Accept)
    : ICommand<Result<CaptaincyOfferDto>>;

public sealed record CancelCaptaincyOfferCommand(Guid TeamId, Guid OfferId, Guid CaptainPlayerId)
    : ICommand<Result>;

public sealed record GetPendingCaptaincyOfferQuery(Guid TeamId, Guid RequestingPlayerId)
    : IQuery<Result<CaptaincyOfferDto?>>;
