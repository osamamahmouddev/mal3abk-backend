using Malabak.Modules.Matches.Application.Common;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Application.Matches.VenueBooking;

/// <summary>A member of <paramref name="TeamId"/> marks the external venue as booked, or as no longer booked.</summary>
public sealed record UpdateVenueBookingCommand(
    Guid MatchId,
    Guid TeamId,
    Guid CallerPlayerId,
    bool Booked) : ICommand<Result<MatchDto>>;
