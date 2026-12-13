using System.Collections.Generic;
using System.Threading.Tasks;
using KakarotMod.KakarotCode.Powers;
using KakarotMod.KakarotCode.Wild;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using KakarotMod.KakarotCode.Characters;

namespace KakarotMod.KakarotCode.Cards.Token;

public class KakarotTenfoldKamehameha() : KakarotCard(2, CardType.Attack, CardRarity.Token, TargetType.AllEnemies)
{
    private bool _wildNeighborsOnPlay;

    public override int CanonicalStarCost => 2;

    public override bool CanBeGeneratedInCombat => false;

    public override bool CanBeGeneratedByModifiers => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [KakarotWildKeyword.Wild];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(40m, ValueProp.Move)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [WildKeywordHoverTip];

    protected override bool IsPlayable =>
        base.IsPlayable && Owner.Creature.HasPower<KakarotSuperSaiyan4Power>();

    protected override bool ShouldGlowGoldInternal => HasWildNeighbors();

    // 两版手动出牌即使耗能为 0 也会走这里，此时牌还在手中。
    public override Task AfterEnergySpent(CardModel card, int amount)
    {
        if (card == this)
        {
            _wildNeighborsOnPlay = HasWildNeighbors();
        }

        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromKakarotCard(this, cardPlay).TargetingAllOpponents(CombatState)
            .WithHitVfxNode(KakarotCombatPresentation.KiHit(KiHitStyle.Palm, 1.35f))
            .Execute(choiceContext);

        if (!cardPlay.IsAutoPlay && _wildNeighborsOnPlay)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromKakarotCard(this, cardPlay).TargetingAllOpponents(CombatState)
                .WithHitVfxNode(KakarotCombatPresentation.KiHit(KiHitStyle.Palm, 1.35f))
                .Execute(choiceContext);
        }
    }

    private bool HasWildNeighbors()
    {
        var hand = Owner.PlayerCombatState.Hand.Cards;
        for (var i = 1; i < hand.Count - 1; i++)
        {
            if (hand[i] == this)
            {
                return KakarotWildHelper.HasWild(hand[i - 1]) && KakarotWildHelper.HasWild(hand[i + 1]);
            }
        }

        return false;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}
