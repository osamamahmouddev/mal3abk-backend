using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain;

public static class InternalGameErrors
{
    public static readonly Error NotFound = Error.NotFound("InternalGame.NotFound", "Internal game not found.");
    public static readonly Error Forbidden = Error.Forbidden("InternalGame.Forbidden", "Only active team members may access this game; leaders manage it.");
    public static readonly Error InvalidInput = Error.Validation("InternalGame.InvalidInput", "Check the title, UTC schedule, duration, deadline, and players per side (5, 7 or 11).");
    public static readonly Error Closed = Error.Conflict("InternalGame.Closed", "This game is closed or its response deadline has passed.");
    public static readonly Error Stale = Error.Conflict("InternalGame.Stale", "The game has changed. Reload before trying again.");
    public static readonly Error InvalidSquads = Error.Validation("InternalGame.InvalidSquads", "Only confirmed members can be assigned, once each, within each side's capacity.");
    public static readonly Error IncompleteSquads = Error.Validation("InternalGame.IncompleteSquads", "Both sides must have the required number of confirmed players.");
    public static readonly Error ReasonRequired = Error.Validation("InternalGame.ReasonRequired", "A cancellation reason of up to 500 characters is required.");
}
