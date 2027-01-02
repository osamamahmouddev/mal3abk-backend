using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Invitations.CancelTeamInvitation;

public sealed record CancelTeamInvitationCommand(Guid TeamId, Guid InvitationId, Guid CallerPlayerId) : ICommand<Result>;

public sealed class CancelTeamInvitationHandler : ICommandHandler<CancelTeamInvitationCommand, Result>
{
    private readonly ITeamsDbContext _db;
    private readonly IClock _clock;

    public CancelTeamInvitationHandler(ITeamsDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result> HandleAsync(CancelTeamInvitationCommand command, CancellationToken cancellationToken = default)
    {
        var team = await _db.Teams.Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == command.TeamId, cancellationToken);
        if (team is null) return Result.Failure(TeamErrors.NotFound);
        var caller = team.Members.FirstOrDefault(x => x.PlayerId == command.CallerPlayerId && x.IsActive);
        if (caller is null || (caller.Role != TeamRole.Captain && caller.Role != TeamRole.ViceCaptain))
        {
            return Result.Failure(TeamErrors.NotCaptainOrViceCaptain);
        }

        var invitation = await _db.TeamInvitations.FirstOrDefaultAsync(
            x => x.Id == command.InvitationId && x.TeamId == command.TeamId,
            cancellationToken);
        if (invitation is null) return Result.Failure(TeamErrors.InvitationNotFound);
        var cancelled = invitation.Cancel(_clock.UtcNow);
        if (!cancelled.IsSuccess) return cancelled;
        await _db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
