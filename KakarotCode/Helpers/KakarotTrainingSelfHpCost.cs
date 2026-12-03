using System;
using System.Threading.Tasks;
using KakarotMod.KakarotCode.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace KakarotMod.KakarotCode.Helpers;

internal static class KakarotTrainingSelfHpCost
{
    internal static decimal Resolve(decimal baseHpLoss, Creature creature)
    {
        var ssPower = creature?.GetPower<SuperSaiyanFormPower>();
        if (ssPower == null)
        {
            return baseHpLoss;
        }

        var tier = (int)ssPower.Amount;
        var reduction = tier >= 2 ? 2m : 1m;
        return Math.Max(1m, baseHpLoss - reduction);
    }

    public static async Task PayAsync(PlayerChoiceContext choiceContext, CardModel card, CardPlay cardPlay, decimal baseHpCost)
    {
        var hpLoss = Resolve(baseHpCost, card.Owner.Creature);
        await KakarotBetaCompat.DamageFromCard(
            choiceContext,
            card.Owner.Creature,
            hpLoss,
            ValueProp.Unblockable | ValueProp.Unpowered,
            card.Owner.Creature,
            card,
            cardPlay);
    }
}
