using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KakarotMod.KakarotCode.DynamicVars;
using KakarotMod.KakarotCode.Helpers;
using KakarotMod.KakarotCode.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using KakarotMod.KakarotCode.Characters;
using KakarotMod.KakarotCode.Characters.Fx;

namespace KakarotMod.KakarotCode.Cards.Rare;

public class KakarotWhoElseButMe() : KakarotCard(0, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    private const decimal HpCostBase = 5m;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<KakarotSCellPower>()];

    protected override bool ShouldGlowGoldInternal =>
        IsAtOrBelowHalfHp(Owner?.Creature);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new KakarotReducedHpLossVar("ResolvedHpLoss", HpCostBase),
        new DamageVar(15m, ValueProp.Move),
        new DynamicVar("SCells", 5m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        KakarotCombatPresentation.PlayWhoElseButMeBurn(Owner);
        await KakarotTrainingSelfHpCost.PayAsync(choiceContext, this, cardPlay, HpCostBase);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromKakarotCard(this, cardPlay).TargetingAllOpponents(CombatState)
            .BeforeDamage(async () =>
            {
                KakarotCombatPresentation.PlayWhoElseButMeWave(Owner, second: false);
                await Cmd.Wait(KakarotSignatureFx.WaveHitSeconds);
            })
            .WithHitFx(null, null, "blunt_attack.mp3")
            .WithHitVfxNode(KakarotCombatPresentation.KiHit(KiHitStyle.Fist, 1.20f))
            .Execute(choiceContext);

        if (IsAtOrBelowHalfHp(Owner.Creature))
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromKakarotCard(this, cardPlay).TargetingAllOpponents(CombatState)
                .BeforeDamage(async () =>
                {
                    KakarotCombatPresentation.PlayWhoElseButMeWave(Owner, second: true);
                    await Cmd.Wait(KakarotSignatureFx.WaveHitSeconds);
                })
                .WithHitFx(null, null, "blunt_attack.mp3")
                .WithHitVfxNode(KakarotCombatPresentation.KiHit(KiHitStyle.Fist, 1.20f))
                .Execute(choiceContext);
        }

        await KakarotSCellPower.TryGrantCellsAsync(choiceContext, Owner, (int)HpCostBase, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }

    private static bool IsAtOrBelowHalfHp(Creature creature)
    {
        return creature != null && creature.MaxHp > 0 && creature.CurrentHp * 2 <= creature.MaxHp;
    }
}
