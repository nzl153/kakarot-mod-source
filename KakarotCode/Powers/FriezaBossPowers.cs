#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KakarotMod.KakarotCode.Monsters.Frieza;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Models.Powers;

namespace KakarotMod.KakarotCode.Powers;

public sealed class FriezaEmperorGuardPower : KakarotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Reduction", 25m)];

#if STS2_V109
    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
#endif
    {
        if (target != Owner || cardSource?.Type != CardType.Attack)
        {
            return 1m;
        }

        bool forceMemberAlive = Owner.CombatState?.Enemies.Any(static creature =>
            creature.IsAlive && creature.Monster is FriezaMinionBase) == true;
        return forceMemberAlive ? 0.75m : 1m;
    }
}

public sealed class FriezaGoldenStaminaPower : KakarotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StrengthLeft", 4m)];
}

public sealed class FriezaDeathSaucerPower : KakarotPower
{
    private const int TargetStride = 10_000;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override int DisplayAmount => Damage;

    public int TargetIndex => Math.Max(0, Amount / TargetStride - 1);
    public int Damage => Math.Max(0, Amount % TargetStride - 1);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Damage", 0m),
        new DynamicVar("Threshold", 70m),
        new DynamicVar("SaucerDamage", 22m),
    ];

    public override LocString Description
    {
        get
        {
            LocString description = base.Description;
            description.Add("SaucerDamage", FriezaBoss.DeathSaucerDamage);
            return description;
        }
    }

    public override Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        DynamicVars["SaucerDamage"].BaseValue = FriezaBoss.DeathSaucerDamage;
        return Task.CompletedTask;
    }

    public void SetProgress(int targetIndex, int damage, int threshold)
    {
        AssertMutable();
        int cappedDamage = Math.Clamp(damage, 0, threshold);
        DynamicVars["Damage"].BaseValue = cappedDamage;
        DynamicVars["Threshold"].BaseValue = threshold;
        DynamicVars["SaucerDamage"].BaseValue = FriezaBoss.DeathSaucerDamage;
        SetAmount((Math.Max(0, targetIndex) + 1) * TargetStride + cappedDamage + 1);
    }
}

public sealed class FriezaSupernovaChargePower : KakarotPower
{
    private const int TurnStride = 10_000;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override int DisplayAmount => Turns;

    public int Turns => Math.Max(0, Amount / TurnStride);
    public int Damage => Math.Max(0, Amount % TurnStride - 1);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Turns", 3m),
        new DynamicVar("Damage", 0m),
        new DynamicVar("Threshold", 180m),
    ];

    public void SetProgress(int turns, int damage, int threshold)
    {
        AssertMutable();
        int cappedDamage = Math.Clamp(damage, 0, threshold);
        DynamicVars["Turns"].BaseValue = turns;
        DynamicVars["Damage"].BaseValue = cappedDamage;
        DynamicVars["Threshold"].BaseValue = threshold;
        SetAmount(Math.Max(0, turns) * TurnStride + cappedDamage + 1);
    }
}

public sealed class FriezaBlackPressurePower : KakarotPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("SafeCards", 3m),
        new DynamicVar("Played", 0m),
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        SetAmount(1);
        DynamicVars["Played"].BaseValue = 0m;

        // 阶段 3 的持续压力：每回合补 1 层。虚弱/易伤是回合计数，回合结束会自动扣 1，
        // 所以这里是"维持常驻 1 层"，不是叠强度（倍率写死 0.75 / 1.5）。
        await PowerCmd.Apply<WeakPower>(choiceContext, player.Creature, 1m, Owner, null);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, player.Creature, 1m, Owner, null);
    }

    public override async Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel card = cardPlay.Card;
        if (card.Owner != Owner.Player || card.Rarity == CardRarity.Basic)
        {
            return;
        }

        int nonBasicCardsPlayed = Amount;
        SetAmount(nonBasicCardsPlayed + 1);
        DynamicVars["Played"].BaseValue = nonBasicCardsPlayed;
        if (nonBasicCardsPlayed <= 3 || card.Pile?.Type == PileType.Exhaust)
        {
            return;
        }

        Flash();
        await CardCmd.Exhaust(choiceContext, card);
    }
}

// 利库姆蓄力中：格挡被打破，下一次重击就泄劲。只用来显示和标记，逻辑在利库姆身上。
public sealed class FriezaRecoomeChargePower : KakarotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Heavy", 20m),
        new DynamicVar("Broken", 8m),
    ];

    public override LocString Description
    {
        get
        {
            LocString description = base.Description;
            description.Add("Heavy", FriezaRecoome.HeavyDamage);
            description.Add("Broken", FriezaRecoome.HeavyBrokenDamage);
            return description;
        }
    }

    public override Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        DynamicVars["Heavy"].BaseValue = FriezaRecoome.HeavyDamage;
        DynamicVars["Broken"].BaseValue = FriezaRecoome.HeavyBrokenDamage;
        return Task.CompletedTask;
    }
}

// 基纽还没换过身。第一次号令时若巴特与吉斯存活，两边交换当前生命值。
public sealed class FriezaGinyuBodyChangePower : KakarotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
}

// 巴特与吉斯的配合：粉碎球打穿格挡，紫色彗星才全力出手。
public sealed class FriezaJeiceComboPower : KakarotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("CometDamage", 4m),
        new DynamicVar("CometWeakDamage", 3m),
    ];

    public override Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        DynamicVars["CometDamage"].BaseValue = FriezaBurterJeice.CometDamage;
        DynamicVars["CometWeakDamage"].BaseValue = FriezaBurterJeice.CometWeakDamage;
        return Task.CompletedTask;
    }
}
