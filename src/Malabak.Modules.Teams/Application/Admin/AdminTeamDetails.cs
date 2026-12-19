using Malabak.Modules.Teams.Domain;

namespace Malabak.Modules.Teams.Application.Admin;

public sealed record AdminTeamMemberDetails(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    string? AvatarUrl,
    TeamRole Role,
    int? JerseyNumber,
    string? Position,
    DateTime JoinedAtUtc);

public sealed record AdminTeamJoinRequestDetails(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    string? Message,
    JoinRequestStatus Status,
    DateTime CreatedAtUtc,
    DateTime? ReviewedAtUtc);

public sealed record AdminTeamReportDetails(
    Guid Id,
    Guid ReporterTeamId,
    string? ReporterTeamName,
    Guid ReporterPlayerId,
    Guid? MatchId,
    Guid? ChallengeId,
    FairPlayReportCategory Category,
    string Description,
    FairPlayReportStatus Status,
    FairPlayPenaltyType PenaltyType,
    int? PointsDeducted,
    string? AdminDecisionNotes,
    string? AppealReason,
    DateTime CreatedAtUtc,
    DateTime? AdminReviewedAtUtc);

public sealed record AdminTeamDetails(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string? LogoUrl,
    string? CoverUrl,
    string City,
    string Governorate,
    string? District,
    Guid CaptainId,
    string CaptainName,
    bool IsPublic,
    bool IsRecruiting,
    bool IsOpenForChallenges,
    bool IsSuspended,
    string? SuspensionReason,
    DateTime? SuspendedAtUtc,
    double Rating,
    double RatingDeviation,
    int MatchesPlayed,
    int Wins,
    int Draws,
    int Losses,
    int GoalsFor,
    int GoalsAgainst,
    string? TacticsFormationName,
    int? TacticsPlayersPerSide,
    DateTime? TacticsUpdatedAtUtc,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    int MembersCount,
    int PendingJoinRequestsCount,
    int ReportsCount,
    IReadOnlyList<AdminTeamMemberDetails> Members,
    IReadOnlyList<AdminTeamJoinRequestDetails> JoinRequests,
    IReadOnlyList<AdminTeamReportDetails> Reports);
