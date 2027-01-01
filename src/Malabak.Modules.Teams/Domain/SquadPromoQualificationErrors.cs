using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

public static class SquadPromoQualificationErrors
{
    public static readonly Error Invalid = new(
        "Teams.SquadPromoInvalidQualification",
        "A squad promo qualification requires a team and at least five members.");
}
