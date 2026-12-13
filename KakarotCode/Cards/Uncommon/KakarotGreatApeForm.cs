using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using KakarotMod.KakarotCode.Cards.Token;
using KakarotMod.KakarotCode.Wild;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;

namespace KakarotMod.KakarotCode.Cards.Uncommon;

public class KakarotGreatApeForm() : KakarotCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move),
        new DynamicVar("WildPicks", 2m),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [WildKeywordHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        await KakarotWildHelper.GrantWildToSelectedHandCardsAsync(choiceContext, Owner, this, (int)DynamicVars["WildPicks"].BaseValue);

        var outOfControl = CombatState.CreateCard<KakarotOutOfControl>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(outOfControl, PileType.Draw, Owner, CardPilePosition.Random);
        var outOfControlDiscard = CombatState.CreateCard<KakarotOutOfControl>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(outOfControlDiscard, PileType.Discard, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}
