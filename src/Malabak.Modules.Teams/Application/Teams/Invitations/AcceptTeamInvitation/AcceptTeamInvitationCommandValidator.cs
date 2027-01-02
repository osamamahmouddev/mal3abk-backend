using FluentValidation;
using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Application.SquadPromo;

namespace Malabak.Modules.Teams.Application.Teams.Invitations.AcceptTeamInvitation;

public sealed class AcceptTeamInvitationCommandValidator : AbstractValidator<AcceptTeamInvitationCommand>
{
    public AcceptTeamInvitationCommandValidator()
    {
        RuleFor(x => x.PlayerId)
            .NotEmpty()
            .WithMessage("PlayerId is required.");

        RuleFor(x => x.InviteCode)
            .NotEmpty()
            .WithMessage("Invite code is required.")
            .Must(code => code?.Trim().Length is TeamInviteCodes.Length or SquadPromoInviteCode.Length)
            .WithMessage("Invite code must be a team code or a squad campaign code.");
    }
}
