using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Invitations.GetPendingTeamInvitations;

public sealed record GetPendingTeamInvitationsQuery(Guid TeamId, Guid CallerPlayerId)
    : IQuery<Result<IReadOnlyList<PendingTeamInvitationDto>>>;

public sealed class GetPendingTeamInvitationsHandler
    : IQueryHandler<GetPendingTeamInvitationsQuery, Result<IReadOnlyList<PendingTeamInvitationDto>>>
{
    private readonly ITeamsDbContext _db;
    private readonly IUserAccountsContract? _accounts;
    private readonly IClock _clock;

    public GetPendingTeamInvitationsHandler(ITeamsDbContext db, IClock clock, IUserAccountsContract? accounts = null)
    {
        _db = db;
        _clock = clock;
        _accounts = accounts;
    }

    public async Task<Result<IReadOnlyList<PendingTeamInvitationDto>>> HandleAsync(
        GetPendingTeamInvitationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var team = await _db.Teams.Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == query.TeamId, cancellationToken);
        if (team is null) return Result.Failure<IReadOnlyList<PendingTeamInvitationDto>>(TeamErrors.NotFound);
        var caller = team.Members.FirstOrDefault(x => x.PlayerId == query.CallerPlayerId && x.IsActive);
        if (caller is null || (caller.Role != TeamRole.Captain && caller.Role != TeamRole.ViceCaptain))
        {
            return Result.Failure<IReadOnlyList<PendingTeamInvitationDto>>(TeamErrors.NotCaptainOrViceCaptain);
        }

        var invitations = await _db.TeamInvitations
            .Where(x => x.TeamId == query.TeamId && x.Status == TeamInvitationStatus.Pending)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        var changed = false;
        foreach (var invitation in invitations) changed |= invitation.ExpireIfNeeded(_clock.UtcNow);
        if (changed) await _db.SaveChangesAsync(cancellationToken);

        var pending = invitations.Where(x => x.Status == TeamInvitationStatus.Pending).ToList();
        var profiles = _accounts is null
            ? new Dictionary<Guid, PublicUserProfileSummary>()
            : await _accounts.GetPublicProfilesAsync(pending.Select(x => x.InvitedPlayerId).ToArray(), cancellationToken);
        return Result.Success<IReadOnlyList<PendingTeamInvitationDto>>(pending.Select(x =>
        {
            profiles.TryGetValue(x.InvitedPlayerId, out var profile);
            return new PendingTeamInvitationDto(x.Id, x.TeamId, x.InvitedPlayerId, profile?.FullName, profile?.AvatarUrl, x.CreatedAtUtc, x.ExpiresAtUtc);
        }).ToList());
    }
}
