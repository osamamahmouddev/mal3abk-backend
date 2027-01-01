using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Invitations.PreviewTeamInvitation;

/// <summary>
/// Resolves an invite code (from a shared link or typed) to its team so the player can see where it leads and confirm.
/// A malformed, unknown, rotated or suspended team's code all answer <see cref="TeamErrors.InvalidInviteCode"/>, so the
/// answer never tells codes apart; an expired one says so, as joining would.
/// </summary>
public sealed class PreviewTeamInvitationHandler : IQueryHandler<PreviewTeamInvitationQuery, Result<TeamInvitePreviewDto>>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;
    private readonly ISquadPromoCampaignService? _campaigns;

    public PreviewTeamInvitationHandler(ITeamsDbContext dbContext, IClock clock, ISquadPromoCampaignService? campaigns = null)
    {
        _dbContext = dbContext;
        _clock = clock;
        _campaigns = campaigns;
    }

    public async Task<Result<TeamInvitePreviewDto>> HandleAsync(PreviewTeamInvitationQuery query, CancellationToken cancellationToken = default)
    {
        var code = TeamInviteCodes.Normalize(query.InviteCode);
        var campaignTeamId = code is null && _campaigns is not null
            ? await _campaigns.FindTeamAsync(query.InviteCode, cancellationToken)
            : null;
        if (code is null && campaignTeamId is null)
        {
            return Result.Failure<TeamInvitePreviewDto>(TeamErrors.InvalidInviteCode);
        }

        var targetedInvitation = code is null
            ? null
            : await _dbContext.TeamInvitations
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.InviteCode == code && x.Status == TeamInvitationStatus.Pending, cancellationToken);
        if (targetedInvitation is not null)
        {
            if (targetedInvitation.ExpiresAtUtc <= _clock.UtcNow)
            {
                return Result.Failure<TeamInvitePreviewDto>(TeamErrors.InvitationExpired);
            }

            if (targetedInvitation.InvitedPlayerId != query.PlayerId)
            {
                return Result.Failure<TeamInvitePreviewDto>(TeamErrors.InvitationNotForPlayer);
            }
        }

        var invitedTeamId = campaignTeamId ?? targetedInvitation?.TeamId;
        var team = await _dbContext.Teams
            .AsNoTracking()
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => invitedTeamId != null ? t.Id == invitedTeamId : t.InviteCode == code, cancellationToken);
        if (team is null || team.IsSuspended)
        {
            return Result.Failure<TeamInvitePreviewDto>(TeamErrors.InvalidInviteCode);
        }

        if (invitedTeamId is null && team.InviteCodeExpiresAtUtc is { } expires && expires < _clock.UtcNow)
        {
            return Result.Failure<TeamInvitePreviewDto>(TeamErrors.InviteCodeExpired);
        }

        var active = team.Members.Where(m => m.IsActive).ToList();
        return Result.Success(new TeamInvitePreviewDto(
            team.Id, team.Name, team.LogoUrl, team.City, team.Governorate, team.District,
            active.Count, Team.MaxTeamMembers,
            campaignTeamId is null ? targetedInvitation?.ExpiresAtUtc ?? team.InviteCodeExpiresAtUtc : null,
            active.Exists(m => m.PlayerId == query.PlayerId)));
    }
}
