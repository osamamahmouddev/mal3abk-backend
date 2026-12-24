using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Admin;

public sealed record AdminTeamListItem(
    Guid Id, string Name, string City, Guid CaptainId, int Members, double Rating, int MatchesPlayed, bool IsSuspended, string? SuspensionReason,
    int OpenReportsAgainst, DateTime CreatedAtUtc);

public sealed record AdminTeamPage(IReadOnlyList<AdminTeamListItem> Items, int Page, int PageSize, int Total);

/// <summary>
/// Team moderation for platform staff (TASK-705): find teams (with the fair-play reports against them) and suspend or
/// reactivate them. Suspension blocks captain actions across modules, new members and challenges; it is audited and the
/// captain is told.
/// </summary>
public sealed class AdminTeamModerationService
{
    public const int MaxPageSize = 100;

    private readonly ITeamsDbContext _dbContext;
    private readonly INotificationPublisher _notifications;
    private readonly IAuditLog _audit;
    private readonly IClock _clock;
    private readonly IUserAccountsContract? _accounts;

    public AdminTeamModerationService(
        ITeamsDbContext dbContext,
        INotificationPublisher notifications,
        IAuditLog audit,
        IClock clock,
        IUserAccountsContract? accounts = null)
    {
        _dbContext = dbContext;
        _notifications = notifications;
        _audit = audit;
        _clock = clock;
        _accounts = accounts;
    }

    public async Task<Result<AdminTeamDetails>> GetDetailsAsync(Guid teamId, CancellationToken cancellationToken = default)
    {
        var team = await _dbContext.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == teamId, cancellationToken);
        if (team is null)
        {
            return Result.Failure<AdminTeamDetails>(TeamErrors.NotFound);
        }

        var members = await _dbContext.TeamMembers.AsNoTracking()
            .Where(member => member.TeamId == teamId && member.IsActive)
            .OrderBy(member => member.Role).ThenBy(member => member.JoinedAtUtc)
            .Select(member => new
            {
                member.Id,
                member.PlayerId,
                member.Role,
                member.JerseyNumber,
                member.Position,
                member.JoinedAtUtc
            })
            .ToListAsync(cancellationToken);

        var joinRequests = await _dbContext.TeamJoinRequests.AsNoTracking()
            .Where(request => request.TeamId == teamId)
            .OrderByDescending(request => request.CreatedAtUtc)
            .Take(50)
            .Select(request => new
            {
                request.Id,
                request.PlayerId,
                request.Message,
                request.Status,
                request.CreatedAtUtc,
                request.ReviewedAtUtc
            })
            .ToListAsync(cancellationToken);
        var pendingJoinRequestsCount = await _dbContext.TeamJoinRequests.AsNoTracking()
            .CountAsync(request => request.TeamId == teamId && request.Status == JoinRequestStatus.Pending, cancellationToken);

        var reports = await _dbContext.FairPlayReports.AsNoTracking()
            .Where(report => report.ReportedTeamId == teamId)
            .OrderByDescending(report => report.CreatedAtUtc)
            .Take(50)
            .Select(report => new
            {
                report.Id,
                report.ReporterTeamId,
                report.ReporterPlayerId,
                report.MatchId,
                report.ChallengeId,
                report.Category,
                report.Description,
                report.Status,
                report.PenaltyType,
                report.PointsDeducted,
                report.AdminDecisionNotes,
                report.AppealReason,
                report.CreatedAtUtc,
                report.AdminReviewedAtUtc
            })
            .ToListAsync(cancellationToken);
        var reportsCount = await _dbContext.FairPlayReports.AsNoTracking()
            .CountAsync(report => report.ReportedTeamId == teamId, cancellationToken);

        var playerIds = members.Select(member => member.PlayerId)
            .Concat(joinRequests.Select(request => request.PlayerId))
            .Append(team.CaptainId)
            .Distinct()
            .ToArray();
        var profiles = playerIds.Length == 0 || _accounts is null
            ? new Dictionary<Guid, PublicUserProfileSummary>()
            : new Dictionary<Guid, PublicUserProfileSummary>(await _accounts.GetPublicProfilesAsync(playerIds, cancellationToken));

        var reporterTeamIds = reports.Select(report => report.ReporterTeamId).Distinct().ToArray();
        var reporterTeamNames = reporterTeamIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.Teams.AsNoTracking()
                .Where(currentTeam => reporterTeamIds.Contains(currentTeam.Id))
                .ToDictionaryAsync(currentTeam => currentTeam.Id, currentTeam => currentTeam.Name, cancellationToken);

        string PlayerName(Guid playerId) => profiles.GetValueOrDefault(playerId)?.FullName ?? "مستخدم غير معروف";

        var detail = new AdminTeamDetails(
            team.Id,
            team.Name,
            team.Slug,
            team.Description,
            team.LogoUrl,
            team.CoverUrl,
            team.City,
            team.Governorate,
            team.District,
            team.CaptainId,
            PlayerName(team.CaptainId),
            team.IsPublic,
            team.IsRecruiting,
            team.IsOpenForChallenges,
            team.IsSuspended,
            team.SuspensionReason,
            team.SuspendedAtUtc,
            team.Rating,
            team.RatingDeviation,
            team.MatchesPlayed,
            team.Wins,
            team.Draws,
            team.Losses,
            team.GoalsFor,
            team.GoalsAgainst,
            team.TacticsFormationName,
            team.TacticsPlayersPerSide,
            team.TacticsUpdatedAtUtc,
            team.CreatedAtUtc,
            team.UpdatedAtUtc,
            members.Count,
            pendingJoinRequestsCount,
            reportsCount,
            members.Select(member => new AdminTeamMemberDetails(
                member.Id,
                member.PlayerId,
                PlayerName(member.PlayerId),
                profiles.GetValueOrDefault(member.PlayerId)?.AvatarUrl,
                member.Role,
                member.JerseyNumber,
                member.Position,
                member.JoinedAtUtc)).ToList(),
            joinRequests.Select(request => new AdminTeamJoinRequestDetails(
                request.Id,
                request.PlayerId,
                PlayerName(request.PlayerId),
                request.Message,
                request.Status,
                request.CreatedAtUtc,
                request.ReviewedAtUtc)).ToList(),
            reports.Select(report => new AdminTeamReportDetails(
                report.Id,
                report.ReporterTeamId,
                reporterTeamNames.GetValueOrDefault(report.ReporterTeamId),
                report.ReporterPlayerId,
                report.MatchId,
                report.ChallengeId,
                report.Category,
                report.Description,
                report.Status,
                report.PenaltyType,
                report.PointsDeducted,
                report.AdminDecisionNotes,
                report.AppealReason,
                report.CreatedAtUtc,
                report.AdminReviewedAtUtc)).ToList());

        return Result.Success(detail);
    }

    public async Task<Result<AdminTeamPage>> SearchAsync(string? query, bool? suspended, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize || query?.Length > 100)
        {
            return Result.Failure<AdminTeamPage>(Error.Validation("AdminTeams.InvalidFilter", "Invalid team filter."));
        }

        var teams = _dbContext.Teams.AsNoTracking();
        if (suspended is { } s)
        {
            teams = s ? teams.Where(t => t.SuspendedAtUtc != null) : teams.Where(t => t.SuspendedAtUtc == null);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            teams = Guid.TryParse(query.Trim(), out var id)
                ? teams.Where(t => t.Id == id)
                : teams.Where(t => t.Name.ToLower().Contains(term) || t.City.ToLower().Contains(term));
        }

        var total = await teams.CountAsync(cancellationToken);
        var rows = await teams.OrderByDescending(t => t.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new
            {
                t.Id,
                t.Name,
                t.City,
                t.CaptainId,
                t.Rating,
                t.MatchesPlayed,
                t.SuspendedAtUtc,
                t.SuspensionReason,
                t.CreatedAtUtc,
                Members = _dbContext.TeamMembers.Count(m => m.TeamId == t.Id && m.IsActive),
                Reports = _dbContext.FairPlayReports.Count(r => r.ReportedTeamId == t.Id && (r.Status == FairPlayReportStatus.PendingReview || r.Status == FairPlayReportStatus.Appealed))
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(t => new AdminTeamListItem(t.Id, t.Name, t.City, t.CaptainId, t.Members, t.Rating, t.MatchesPlayed,
            t.SuspendedAtUtc is not null, t.SuspensionReason, t.Reports, t.CreatedAtUtc)).ToList();
        return Result.Success(new AdminTeamPage(items, page, pageSize, total));
    }

    public Task<Result<AdminTeamListItem>> SuspendAsync(Guid teamId, string? reason, Guid adminId, CancellationToken cancellationToken = default) =>
        ChangeAsync(teamId, reason, adminId, (t, r) => t.Suspend(r ?? string.Empty, _clock.UtcNow), "admin.team.suspended", NotificationTypes.TeamSuspended, cancellationToken);

    public Task<Result<AdminTeamListItem>> ReactivateAsync(Guid teamId, string? reason, Guid adminId, CancellationToken cancellationToken = default) =>
        ChangeAsync(teamId, reason, adminId, (t, _) => t.Reactivate(_clock.UtcNow), "admin.team.reactivated", NotificationTypes.TeamReactivated, cancellationToken);

    private async Task<Result<AdminTeamListItem>> ChangeAsync(
        Guid teamId, string? reason, Guid adminId, Func<Team, string?, Result> change, string action, string notification, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > Team.MaxSuspensionReasonLength)
        {
            return Result.Failure<AdminTeamListItem>(Error.Validation("AdminTeams.ReasonRequired", "A reason is required."));
        }

        var team = await _dbContext.Teams.FirstOrDefaultAsync(t => t.Id == teamId, cancellationToken);
        if (team is null)
        {
            return Result.Failure<AdminTeamListItem>(TeamErrors.NotFound);
        }

        var result = change(team, reason.Trim());
        if (result.IsFailure)
        {
            return Result.Failure<AdminTeamListItem>(result.Error);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry(action, nameof(Team), teamId.ToString("D"), adminId, AuditActorType.Admin,
            After: new { team.IsSuspended }, Reason: reason.Trim()), cancellationToken);
        await _notifications.PublishAsync(new NotificationRequest(team.CaptainId, notification,
            new Dictionary<string, string> { ["teamId"] = team.Id.ToString("D"), ["teamName"] = team.Name, ["reason"] = reason.Trim() },
            $"{notification}:{team.Id:N}:{_clock.UtcNow:yyyyMMddHHmmss}"), cancellationToken);

        var page = await SearchAsync(team.Id.ToString("D"), null, 1, 1, cancellationToken);
        return Result.Success(page.Value.Items[0]);
    }
}
