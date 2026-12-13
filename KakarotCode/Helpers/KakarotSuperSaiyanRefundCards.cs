using System.Linq;
using System.Threading.Tasks;
using KakarotMod.KakarotCode.Cards.Common;
using KakarotMod.KakarotCode.Cards.Token;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace KakarotMod.KakarotCode.Helpers;

// Retrieves existing progression cards without creating duplicate instances.
internal static class KakarotSuperSaiyanRefundCards
{
    internal static async Task TryRetrieveChargeUpToHand(Player player, AbstractModel source)
    {
        var card = CardPile.GetCards(player, PileType.Draw, PileType.Discard, PileType.Exhaust)
            .FirstOrDefault(c => c is KakarotChargeUp);
        if (card != null)
        {
            await CardPileCmd.Add(card, PileType.Hand, CardPilePosition.Top, source);
        }
    }

    // First-turn recovery only moves a buried transform card; normal delivery remains authoritative.
    internal static async Task TryRetrieveTransformToHandIfBuriedAsync(Player player, AbstractModel source)
    {
        if (!CombatManager.Instance.IsInProgress || player.PlayerCombatState is not { } cs)
        {
            return;
        }

        var card = cs.AllCards.FirstOrDefault(c => c is KakarotSuperSaiyanTransform);
        if (card != null && card.Pile != cs.Hand)
        {
            await CardPileCmd.Add(card, PileType.Hand, CardPilePosition.Top, source);
        }
    }
}
