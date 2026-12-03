using System.Threading.Tasks;
using KakarotMod.KakarotCode.Characters;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace KakarotMod.KakarotCode.Powers;

public sealed class KakarotYouMadeMeMadPower : KakarotPower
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

        var stacks = System.Math.Max(0, Amount);
        if (stacks == 0)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainStars(2m * stacks, player);
        await PlayerCmd.GainEnergy(stacks, player);
    }
}
