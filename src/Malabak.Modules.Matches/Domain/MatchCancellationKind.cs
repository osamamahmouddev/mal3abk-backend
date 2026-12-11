namespace Malabak.Modules.Matches.Domain;

/// <summary>Why a match was called off, which decides who it counts against.</summary>
public enum MatchCancellationKind
{
    None = 0,

    /// <summary>A team withdrew in good time.</summary>
    TeamWithdrew = 1,

    /// <summary>A team withdrew within <see cref="Match.LateWithdrawalWindow"/> of kick-off: counts against that team.</summary>
    LateWithdrawal = 2,

    /// <summary>Nobody booked the pitch by <see cref="Match.BookingDeadline"/> before kick-off: counts against both teams.</summary>
    NotBooked = 3,

    /// <summary>The hour was taken at the venue and the teams moved to another one: counts against nobody.</summary>
    SlotTaken = 4
}
