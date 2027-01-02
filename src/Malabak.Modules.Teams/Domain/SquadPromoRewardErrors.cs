using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

public static class SquadPromoRewardErrors
{
    public static readonly Error Invalid = new(
        "Teams.SquadPromoInvalidReward",
        "A squad promo reward requires a valid team and qualification.");
    public static readonly Error AlreadyConsumed = new(
        "Teams.SquadPromoRewardAlreadyConsumed",
        "The squad promo reward has already been used.");
}
