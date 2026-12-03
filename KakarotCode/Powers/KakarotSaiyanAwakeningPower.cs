using System.Threading.Tasks;
using KakarotMod.KakarotCode.Characters;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace KakarotMod.KakarotCode.Powers;

public sealed class KakarotSaiyanAwakeningPower : KakarotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterApplied(Creature applier, CardModel cardSource)
    {
        KakarotCombatPresentation.EnsurePowerFx(Owner);
        return base.AfterApplied(applier, cardSource);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        // 读档回到战斗时不会走 AfterApplied，回合开始补挂一次。
        KakarotCombatPresentation.EnsurePowerFx(Owner);

        Flash();
        var n = (int)Amount;
        if (n <= 0)
        {
            return;
        }

        await CardPileCmd.AutoPlayFromDrawPile(choiceContext, player, n, CardPilePosition.Top, false);
    }
}
