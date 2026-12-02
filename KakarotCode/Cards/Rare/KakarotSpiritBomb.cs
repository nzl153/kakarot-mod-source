using System.Collections.Generic;
using System.Threading.Tasks;
using KakarotMod.KakarotCode.Characters;
using KakarotMod.KakarotCode.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace KakarotMod.KakarotCode.Cards.Rare;

public class KakarotSpiritBomb() : KakarotCard(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override bool HasStarCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PerX", 8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = Owner.Creature;
        await KakarotUltraInstinctTriggerHelper.RemoveUltraInstinctForms(creature);
        await PowerCmd.Remove<KakarotSuperSaiyanBluePower>(creature);
        await PowerCmd.Remove<KakarotSuperSaiyanGodPower>(creature);
        await PowerCmd.Remove<KakarotSuperSaiyan4Power>(creature);
        await PowerCmd.Remove<KakarotSuperSaiyan4EnergyCapPower>(creature);
        await PowerCmd.Remove<SuperSaiyanFormPower>(creature);
        await PowerCmd.Remove<SuperSaiyanRagePower>(creature);
        await PowerCmd.Remove<KaiokenPower>(creature);

        // 必须在形态解除之后：每次解除都会刷新立绘，先举手会被冲掉。
        KakarotCombatPresentation.TryPlaySpiritBomb(Owner, cardPlay);

        var starX = ResolveStarXValue();
        var totalDamage = starX * DynamicVars["PerX"].BaseValue;
        if (totalDamage <= 0)
        {
            return;
        }

        // 伤害等球砸到再结算：汇聚 1.05s + 甩臂 0.22s + 飞行 0.22s ≈ 1.49s。
        // 快速/标准两档给同一个值 —— 特效是实时 tween，不随游戏速度缩放，
        // 给不同值会让快速模式下伤害早于球落地。
        const float spiritBombImpactDelay = 1.45f;
        await DamageCmd.Attack(totalDamage).FromKakarotCard(this, cardPlay).TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .WithWaitBeforeHit(spiritBombImpactDelay, spiritBombImpactDelay)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PerX"].UpgradeValueBy(2m);
    }
}
