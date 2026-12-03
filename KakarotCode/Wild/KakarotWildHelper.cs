using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using KakarotMod.KakarotCode.Helpers;
using KakarotMod.KakarotCode.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace KakarotMod.KakarotCode.Wild;

public static class KakarotWildHelper
{
    public static bool HasWild(CardModel card) => card.Keywords.Contains(KakarotWildKeyword.Wild);

    public static void EnsureWildActsUpgradedIfSs4(Player player, CardModel card)
    {
        if (player?.Creature.GetPower<KakarotSuperSaiyan4Power>() == null || card == null)
        {
            return;
        }

        if (!HasWild(card) || card.IsUpgraded)
        {
            return;
        }

        try
        {
            card.UpgradeInternal();
            card.FinalizeUpgradeInternal();
        }
        catch (Exception ex)
        {
            // Skip invalid max-upgrade cards supplied by saves or other mods.
            GD.PrintErr($"[Kakarot] Skip Wild auto-upgrade for {card.Id.Entry}: {ex.Message}");
        }
    }

    public static void UpgradeAllWildCardsInCombat(Player player)
    {
        if (player?.Creature.GetPower<KakarotSuperSaiyan4Power>() == null)
        {
            return;
        }

        foreach (var c in player.PlayerCombatState.AllCards.ToList())
        {
            EnsureWildActsUpgradedIfSs4(player, c);
        }
    }

    public static async Task GrantWildToSelectedHandCardsAsync(PlayerChoiceContext choiceContext, Player owner, CardModel source, int maxPicks)
    {
        // 结算期间自己还在手牌里，所以 Count 要排除自己，否则会要求选一张选不出来的牌，UI 确认不了。
        var selectable = owner.PlayerCombatState.Hand.Cards.Count(c => c != source);
        var pickCount = Math.Min(maxPicks, selectable);
        if (pickCount <= 0)
        {
            return;
        }

        // 下限 0：手牌在结算中途变化时 UI 也能确认。
        var chosen = await KakarotCardSelectHelper.FromHandSelectRangeAsync(choiceContext, owner, 0, pickCount, source);

        foreach (var card in chosen.Where(c => c != null && c != source).Take(pickCount))
        {
            card.AddKeyword(KakarotWildKeyword.Wild);
            // 选牌跨了 await，按原写法重新读出牌者
            EnsureWildActsUpgradedIfSs4(source.Owner, card);
        }
    }
}
