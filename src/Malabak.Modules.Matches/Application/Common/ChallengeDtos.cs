using Malabak.Modules.Matches.Domain;

namespace Malabak.Modules.Matches.Application.Common;

public sealed record TeamChallengeDto(
    Guid Id,
    Guid ChallengerTeamId,
    string? ChallengerTeamName,
    Guid ChallengedTeamId,
    string? ChallengedTeamName,
    Guid ChallengerCaptainId,
    DateTime ProposedDateUtc,
    int ProposedDurationMinutes,
    Guid? ProposedPitchId,
    Guid? ProposedVenueId,
    string? ProposedVenueName,
    string? Notes,
    ChallengeStatus Status,
    Guid CurrentTurnTeamId,
    bool IsMyTurn,
    DateTime? AcceptedAtUtc,
    DateTime? DeclinedAtUtc,
    string? DeclinedReason,
    Guid? MatchId,
    Guid? BookingId,
    string? BookingDeepLink,
    DateTime CreatedAtUtc,
    ExternalVenueDto? ProposedExternalVenue = null)
{
    public bool IsPitchBooked { get; init; }
}

/// <summary>
/// Safe summary used by the all-teams challenge feed. Private challenge data
/// such as captain ids, notes, booking links and external venue coordinates is
/// intentionally excluded from this DTO.
/// </summary>
public sealed record GlobalChallengeDto(
    Guid Id,
    Guid ChallengerTeamId,
    string ChallengerTeamName,
    Guid ChallengedTeamId,
    string ChallengedTeamName,
    DateTime ProposedDateUtc,
    int ProposedDurationMinutes,
    string? ProposedVenueName,
    ChallengeStatus Status,
    DateTime CreatedAtUtc);

/// <summary>A pitch outside Malabak: shown with its location and number only to the two teams.</summary>
public sealed record ExternalVenueDto(
    string Name,
    double Latitude,
    double Longitude,
    string PhoneNumber);

/// <summary>A pitch outside Malabak as typed by a team member; validated by <see cref="ExternalVenue.Create"/>.</summary>
public sealed record ExternalVenueRequest(
    string? Name,
    double? Latitude,
    double? Longitude,
    string? PhoneNumber);

public sealed record SendChallengeRequest(
    Guid ChallengerTeamId,
    Guid ChallengedTeamId,
    DateTime ProposedDateUtc,
    int DurationMinutes,
    Guid? ProposedPitchId,
    Guid? ProposedVenueId,
    string? ProposedVenueName,
    string? Notes,
    ExternalVenueRequest? ExternalVenue = null);

public enum ChallengeResponseAction
{
    Accept = 1,
    Decline = 2,
    CounterPropose = 3
}

public sealed record RespondToChallengeRequest(
    Guid RespondingTeamId,
    ChallengeResponseAction Action,
    DateTime? NewProposedDateUtc,
    int? NewDurationMinutes,
    Guid? NewProposedPitchId,
    Guid? NewProposedVenueId,
    string? NewProposedVenueName,
    string? Notes,
    string? DeclineReason,
    ExternalVenueRequest? NewExternalVenue = null);

public sealed record LinkChallengeBookingRequest(
    Guid TeamId,
    Guid BookingId);
