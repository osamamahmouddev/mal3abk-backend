using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.SquadPromo;

public static class SquadPromoErrors
{
    public static readonly Error Disabled = new("Teams.SquadPromoDisabled", "Squad promo is not available.");
    public static readonly Error InviteNotFound = new("Teams.SquadPromoInviteNotFound", "This squad promo link is unavailable.");
    public static readonly Error NotActiveMember = new("Teams.SquadPromoNotActiveMember", "An active team member is required.");
}
