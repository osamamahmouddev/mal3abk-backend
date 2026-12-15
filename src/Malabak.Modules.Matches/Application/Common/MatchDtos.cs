namespace Malabak.Modules.Matches.Application.Common;

public sealed record PagedList<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record MatchDto(
    Guid Id,
    Guid? ChallengeId,
    Guid HomeTeamId,
    string HomeTeamName,
    Guid AwayTeamId,
    string AwayTeamName,
    Guid? PitchId,
    Guid? VenueId,
    string? VenueName,
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    int DurationMinutes,
    Guid? BookingId,
    string Status,
    string Outcome,
    int? HomeScore,
    int? AwayScore,
    string ResultStatus,
    Guid? ResultSubmittedByTeamId,
    string? DisputeReason,
    DateTime? DisputedAtUtc,
    string? BookingDeepLink,
    string? Notes,
    DateTime CreatedAtUtc,
    bool IsExternalVenue = false,
    ExternalVenueDto? ExternalVenue = null,
    string VenueBookingStatus = nameof(Domain.VenueBookingStatus.NotRequired),
    Guid? VenueBookedByTeamId = null,
    DateTime? VenueBookedAtUtc = null,
    MatchBookingReceiptDto? BookingReceipt = null)
{
    /// <summary>Why the match was called off (None, TeamWithdrew, LateWithdrawal, NotBooked, SlotTaken).</summary>
    public string CancellationKind { get; init; } = nameof(Domain.MatchCancellationKind.None);

    public string? CancellationReason { get; init; }

    public Guid? CancelledByTeamId { get; init; }

    /// <summary>The pitch must be booked by then or the match is called off.</summary>
    public DateTime BookingDeadlineUtc { get; init; }

    /// <summary>Set when the hour was booked by someone else at the venue; the teams should pick another one.</summary>
    public DateTime? SlotTakenAtUtc { get; init; }
}

/// <summary>How reliable a team is about matches it agreed to, over the last <see cref="Days"/> days.</summary>
public sealed record TeamReliabilityDto(Guid TeamId, int Days, int Played, int Withdrawals, int LateWithdrawals, int NotBooked);

public sealed record WithdrawFromMatchRequest(string? Reason);

public sealed record ProposeNewMatchTimeRequest(DateTime NewStartUtc, int? DurationMinutes = null, Guid? PitchId = null);

public sealed record MatchBookingReceiptDto(
    Guid BookingId,
    string BookingReference,
    string Status,
    decimal DepositAmount,
    decimal OnlinePaidAmount,
    string Currency,
    bool IsDepositPaid,
    DateTime? PaidAtUtc);

public sealed record MatchAttendanceDto(
    Guid PlayerId,
    string PlayerName,
    string? AvatarUrl,
    Domain.MatchAttendanceStatus Status,
    DateTime UpdatedAtUtc);

public sealed record MatchAttendanceSummaryDto(
    IReadOnlyList<MatchAttendanceDto> Items,
    int GoingCount,
    int MaybeCount,
    int NotGoingCount,
    Domain.MatchAttendanceStatus? MyStatus);

public sealed record SubmitMatchResultRequest(
    int HomeScore,
    int AwayScore);

public sealed record VerifyMatchResultRequest(
    Domain.MatchVerificationAction Action,
    string? DisputeReason = null);

public sealed record DisputedMatchDto(
    Guid MatchId,
    Guid HomeTeamId,
    string HomeTeamName,
    Guid AwayTeamId,
    string AwayTeamName,
    int? HomeScore,
    int? AwayScore,
    Guid? DisputingTeamId,
    string? DisputingTeamName,
    string? DisputeReason,
    DateTime? DisputedAtUtc,
    DateTime ScheduledStartUtc);

public sealed record ScheduleMatchRequest(
    Guid AwayTeamId,
    DateTime ScheduledStartUtc,
    int DurationMinutes = 60,
    Guid? PitchId = null,
    Guid? VenueId = null,
    string? VenueName = null,
    Guid? BookingId = null,
    string? Notes = null,
    ExternalVenueRequest? ExternalVenue = null);

public sealed record CancelMatchRequest(
    string? Reason);

public sealed record LinkMatchBookingRequest(
    Guid BookingId);

public sealed record UpdateMatchAttendanceRequest(
    Domain.MatchAttendanceStatus Status);

public sealed record ChallengeEventDto(
    Guid Id,
    string EventType,
    Guid? ActorTeamId,
    string? ActorTeamName,
    DateTime? ProposedDateUtc,
    string? Reason,
    DateTime OccurredAtUtc);

public sealed record ResolveMatchDisputeRequest(
    Domain.MatchDisputeResolutionAction Action,
    string ResolutionNotes,
    int? OfficialHomeScore = null,
    int? OfficialAwayScore = null);

public sealed record MatchResultAuditDto(
    Guid Id,
    Guid MatchId,
    int? PreviousHomeScore,
    int? PreviousAwayScore,
    int? NewHomeScore,
    int? NewAwayScore,
    Domain.ResultVerificationStatus PreviousStatus,
    Domain.ResultVerificationStatus NewStatus,
    Guid ChangedByUserId,
    string ChangeType,
    string? Reason,
    DateTime CreatedAtUtc);
