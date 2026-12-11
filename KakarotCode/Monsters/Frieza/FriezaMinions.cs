#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using KakarotMod.KakarotCode.Helpers;
using KakarotMod.KakarotCode.Powers;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;

namespace KakarotMod.KakarotCode.Monsters.Frieza;

public abstract class FriezaMinionBase : CustomMonsterModel
{
    public override bool HasDeathSfx => false;
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (ReferenceEquals(combatState, CombatState))
        {
            FriezaBossVisuals.EnsureBreathing(Creature, 2.5f);
        }

        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Creature)
        {
            FriezaBossVisuals.PlayHurt(Creature, result.UnblockedDamage);
        }

        return Task.CompletedTask;
    }

    protected IEnumerable<Creature> LivingPlayerCreatures()
    {
        return CombatState.Players
            .Where(static player => player.Creature.IsAlive)
            .Select(static player => player.Creature);
    }

    protected Task<AttackCommand> Attack(
        int damage,
        int hits = 1,
        string hitFx = "vfx/vfx_attack_blunt",
        string? fallbackSfx = null,
        bool hitVfxAtBase = false)
    {
        AttackCommand command = DamageCmd.Attack(damage)
            .WithHitCount(hits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .WithHitFx(hitFx, null, fallbackSfx);
        if (hitVfxAtBase)
        {
            command.WithHitVfxSpawnedAtBase();
        }

        return command.Execute(null);
    }

    protected const string ArrivalMoveId = "ARRIVAL_POSE";

    // 第二波是在玩家回合中途登场的（弗利萨掉到半血就当场召唤），
    // 那时玩家的能量与格挡已经按旧的敌人数量分配完了，紧接着挨两份新输出没有任何招架余地。
    // 让新到场的成员先摆一回合架势：意图照常显示，玩家看得见、下回合才需要应对。
    protected MonsterMoveStateMachine WithArrival(MoveState first, params MonsterState[] rest)
    {
        var arrival = new MoveState(ArrivalMoveId, ArrivalPose, new StunIntent())
        {
            FollowUpState = first,
        };
        return new MonsterMoveStateMachine([arrival, first, .. rest], arrival);
    }

    private Task ArrivalPose(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayCastMotion(Creature, new Color(0.85f, 0.35f, 1.3f, 1f));
        return Task.CompletedTask;
    }
}

public sealed class FriezaGuldo : FriezaMinionBase
{
    private const string VisualPath = "res://Kakarot/Scenes/Frieza/GuldoVisual.tscn";
    private const int GuldoHp = 38;
    private const int GuldoHpAscension = 40;
    private const int GuldoPsychicStrike = 7;
    private const int GuldoPsychicStrikeAscension = 8;

    public override string CustomVisualPath => VisualPath;
    protected override string VisualsPath => VisualPath;
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, GuldoHpAscension, GuldoHp);
    public override int MaxInitialHp => MinInitialHp;

    private static int PsychicStrikeDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, GuldoPsychicStrikeAscension, GuldoPsychicStrike);

    // 时间停止 → 念力打击 → 念力打击。
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var bind = new MoveState("TIME_BIND", TimeBind, new DebuffIntent());
        var strike = new MoveState("PSYCHIC_STRIKE", PsychicStrike, new SingleAttackIntent(PsychicStrikeDamage));
        var strikeAgain = new MoveState("PSYCHIC_STRIKE_AGAIN", PsychicStrike, new SingleAttackIntent(PsychicStrikeDamage));
        bind.FollowUpState = strike;
        strike.FollowUpState = strikeAgain;
        strikeAgain.FollowUpState = bind;
        return new MonsterMoveStateMachine([bind, strike, strikeAgain], bind);
    }

    private async Task TimeBind(IReadOnlyList<Creature> targets)
    {
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.8f);
        FriezaBossVisuals.PlayCastMotion(Creature, new Color(0.18f, 1.2f, 0.8f, 1f));
        FriezaBossVisuals.PlayTimeStop(Creature, targets);
        await KakarotPowerCmd.Apply<NoDrawPower>(targets, 1m, Creature, null);
    }

    private async Task PsychicStrike(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.8f);
        FriezaBossVisuals.PlayCastMotion(Creature, new Color(0.18f, 1.2f, 0.8f, 1f));
        FriezaBossVisuals.PlayTargetPulse(
            LivingPlayerCreatures(),
            new Color(0.1f, 1.25f, 0.78f, 0.9f),
            1.15f, style: "psychic");
        await Attack(PsychicStrikeDamage, hitFx: "vfx/vfx_attack_lightning");
    }
}

public sealed class FriezaRecoome : FriezaMinionBase
{
    private const string VisualPath = "res://Kakarot/Scenes/Frieza/RecoomeVisual.tscn";
    private const int RecoomeHp = 65;
    private const int RecoomeHpAscension = 69;
    private const int ChargeBlock = 8;
    private const int RecoomeBomberDamage = 10;
    private const int RecoomeBomberDamageAscension = 12;
    private const int RecoomeHeavyDamage = 24;
    private const int RecoomeHeavyDamageAscension = 28;
    private const int RecoomeHeavyBrokenDamage = 10;
    private const int RecoomeHeavyBrokenDamageAscension = 12;

    private MoveState? _heavyBroken;

    public override string CustomVisualPath => VisualPath;
    protected override string VisualsPath => VisualPath;
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, RecoomeHpAscension, RecoomeHp);
    public override int MaxInitialHp => MinInitialHp;

    private static int BomberDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, RecoomeBomberDamageAscension, RecoomeBomberDamage);
    public static int HeavyDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, RecoomeHeavyDamageAscension, RecoomeHeavyDamage);
    public static int HeavyBrokenDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, RecoomeHeavyBrokenDamageAscension, RecoomeHeavyBrokenDamage);

    // 轰击 → 蓄力（得格挡）→ 重击。蓄力的格挡被打破，重击就泄了劲。
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var bomber = new MoveState("RECOOME_BOMBER", RecoomeBomber, new SingleAttackIntent(BomberDamage));
        var charge = new MoveState("RECOOME_CHARGE", RecoomeCharge, new DefendIntent(), new BuffIntent());
        var heavy = new MoveState("RECOOME_HEAVY", RecoomeHeavy, new SingleAttackIntent(HeavyDamage));
        _heavyBroken = new MoveState("RECOOME_HEAVY_BROKEN", RecoomeHeavyBroken, new SingleAttackIntent(HeavyBrokenDamage));
        bomber.FollowUpState = charge;
        charge.FollowUpState = heavy;
        heavy.FollowUpState = bomber;
        _heavyBroken.FollowUpState = bomber;
        return new MonsterMoveStateMachine([bomber, charge, heavy, _heavyBroken], bomber);
    }

    public override async Task AfterDamageReceivedLate(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Creature || !result.WasBlockBroken || !Creature.HasPower<FriezaRecoomeChargePower>())
        {
            return;
        }

        await PowerCmd.Remove<FriezaRecoomeChargePower>(Creature);
        FriezaBossVisuals.PlayGuardBreak(Creature);
        SetMoveImmediate(_heavyBroken!, forceTransition: true);
    }

    private async Task RecoomeCharge(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayCastMotion(Creature, new Color(1.4f, 0.45f, 0.4f, 1f));
        FriezaBossVisuals.PlayChargeGuard(Creature);
        await CreatureCmd.GainBlock(Creature, ChargeBlock, ValueProp.Move, null);
        await KakarotPowerCmd.Apply<FriezaRecoomeChargePower>(Creature, 1m, Creature, null);
    }

    private async Task RecoomeBomber(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayAttackMotion(Creature, 24f);
        FriezaBossVisuals.PlayEnergyBolts(
            Creature,
            LivingPlayerCreatures(),
            new Color(1.5f, 0.42f, 0.08f, 1f),
            new Color(1.5f, 1.05f, 0.25f, 1f),
            sizeMultiplier: 1.1f,
            arcHeight: 70f);
        await Attack(BomberDamage);
    }

    private async Task RecoomeHeavy(IReadOnlyList<Creature> _)
    {
        await PowerCmd.Remove<FriezaRecoomeChargePower>(Creature);
        FriezaBossVisuals.ClearChargeGuard(Creature);
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.6f);
        FriezaBossVisuals.PlayDash(Creature, new Color(1f, 0.5f, 0.2f), 0.25f);
        FriezaBossVisuals.PlayTargetPulse(
            LivingPlayerCreatures(),
            new Color(1.5f, 0.4f, 0.08f, 0.9f),
            1.35f, style: "heavy");
        await Attack(
            HeavyDamage,
            hitFx: "vfx/vfx_heavy_blunt",
            fallbackSfx: null,
            hitVfxAtBase: true);
    }

    private async Task RecoomeHeavyBroken(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.5f);
        FriezaBossVisuals.PlayDash(Creature, new Color(0.8f, 0.7f, 0.6f), 0.15f, 320f);
        await Attack(HeavyBrokenDamage);
    }
}

public sealed class FriezaCaptainGinyu : FriezaMinionBase
{
    private const string VisualPath = "res://Kakarot/Scenes/Frieza/CaptainGinyuVisual.tscn";
    private const int GinyuHp = 80;
    private const int GinyuHpAscension = 85;
    private const int GinyuComboDamage = 8;
    private const int GinyuComboDamageAscension = 9;

    public override string CustomVisualPath => VisualPath;
    protected override string VisualsPath => VisualPath;
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, GinyuHpAscension, GinyuHp);
    public override int MaxInitialHp => MinInitialHp;

    private static int ComboDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, GinyuComboDamageAscension, GinyuComboDamage);

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await KakarotPowerCmd.Apply<FriezaGinyuBodyChangePower>(Creature, 1m, Creature, null);
    }

    // 登场 → 连击 → 号令（第一次且巴特与吉斯还活着时改为换身）→ 连击……
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var combo = new MoveState("GINYU_COMBO", GinyuCombo, new MultiAttackIntent(ComboDamage, 2));
        var bodyChange = new MoveState("BODY_CHANGE", BodyChange, new BuffIntent());
        var command = new MoveState("FIGHTING_COMMAND", FightingCommand, new DefendIntent());
        var order = new ConditionalBranchState("GINYU_ORDER");
        order.AddState(bodyChange, () => Creature.HasPower<FriezaGinyuBodyChangePower>() && Partner() != null);
        order.AddState(command, () => true);
        combo.FollowUpState = order;
        bodyChange.FollowUpState = combo;
        command.FollowUpState = combo;
        return WithArrival(combo, order, bodyChange, command);
    }

    private Creature? Partner() =>
        CombatState.Enemies.FirstOrDefault(static enemy => enemy.IsAlive && enemy.Monster is FriezaBurterJeice);

    private async Task BodyChange(IReadOnlyList<Creature> _)
    {
        await PowerCmd.Remove<FriezaGinyuBodyChangePower>(Creature);
        Creature? partner = Partner();
        if (partner == null)
        {
            await CreatureCmd.GainBlock(Creature, 8m, ValueProp.Move, null);
            return;
        }

        FriezaBossVisuals.PlayBodyChange(Creature, partner);
        decimal mine = Creature.CurrentHp;
        decimal theirs = partner.CurrentHp;
        await CreatureCmd.SetCurrentHp(Creature, theirs);
        await CreatureCmd.SetCurrentHp(partner, mine);
    }

    private async Task FightingCommand(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayCastMotion(Creature, new Color(0.85f, 0.35f, 1.3f, 1f));
        await CreatureCmd.GainBlock(Creature, 8m, ValueProp.Move, null);
    }

    private async Task GinyuCombo(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.6f);
        FriezaBossVisuals.PlayDash(Creature, new Color(0.75f, 0.4f, 1f), 0.3f);
        FriezaBossVisuals.PlayTargetPulse(LivingPlayerCreatures(),
            new Color(0.70f, 0.30f, 0.95f), 0.95f, style: "combo");
        await Attack(ComboDamage, 2, "vfx/vfx_attack_blunt");
    }
}

public sealed class FriezaBurterJeice : FriezaMinionBase
{
    private const string VisualPath = "res://Kakarot/Scenes/Frieza/BurterJeiceVisual.tscn";
    private const int BurterJeiceHp = 80;
    private const int BurterJeiceHpAscension = 85;
    private const int JeiceCrusherDamage = 10;
    private const int JeiceCrusherDamageAscension = 12;
    private const int PurpleCometDamage = 5;
    private const int PurpleCometDamageAscension = 6;
    private const int PurpleCometWeakDamage = 4;
    private const int PurpleCometWeakDamageAscension = 5;

    private bool _crusherLanded;

    public override string CustomVisualPath => VisualPath;
    protected override string VisualsPath => VisualPath;
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, BurterJeiceHpAscension, BurterJeiceHp);
    public override int MaxInitialHp => MinInitialHp;

    private static int CrusherBallDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, JeiceCrusherDamageAscension, JeiceCrusherDamage);
    public static int CometDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, PurpleCometDamageAscension, PurpleCometDamage);
    public static int CometWeakDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, PurpleCometWeakDamageAscension, PurpleCometWeakDamage);

    private bool CrusherLanded
    {
        get => _crusherLanded;
        set
        {
            AssertMutable();
            _crusherLanded = value;
        }
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await KakarotPowerCmd.Apply<FriezaJeiceComboPower>(Creature, 1m, Creature, null);
    }

    // 吉斯先扔粉碎球探路，打穿格挡巴特才全力接紫色彗星。
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var crusherBall = new MoveState("CRUSHER_BALL", CrusherBall, new SingleAttackIntent(CrusherBallDamage));
        var comet = new MoveState("PURPLE_COMET", PurpleComet, new MultiAttackIntent(CometDamage, 3));
        var cometWeak = new MoveState("PURPLE_COMET_WEAK", PurpleCometWeak, new MultiAttackIntent(CometWeakDamage, 2));
        var followUp = new ConditionalBranchState("BURTER_FOLLOW_UP");
        followUp.AddState(comet, () => CrusherLanded);
        followUp.AddState(cometWeak, () => true);
        crusherBall.FollowUpState = followUp;
        comet.FollowUpState = crusherBall;
        cometWeak.FollowUpState = crusherBall;
        return WithArrival(crusherBall, followUp, comet, cometWeak);
    }

    private async Task CrusherBall(IReadOnlyList<Creature> _)
    {
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.8f);
        FriezaBossVisuals.PlayEnergyBolts(
            Creature,
            LivingPlayerCreatures(),
            new Color(1.5f, 0.1f, 0.12f, 1f),
            new Color(1.5f, 0.55f, 0.15f, 1f),
            sizeMultiplier: 1.45f,
            arcHeight: 118f);
        AttackCommand command = await Attack(CrusherBallDamage, hitFx: "vfx/vfx_starry_impact");
        CrusherLanded = command.Results.SelectMany(static hits => hits).Any(static hit => hit.UnblockedDamage > 0);
        FriezaBossVisuals.PlayComboSignal(Creature, CrusherLanded);
    }

    private Task PurpleComet(IReadOnlyList<Creature> _) => Comet(CometDamage, 3);

    private Task PurpleCometWeak(IReadOnlyList<Creature> _) => Comet(CometWeakDamage, 2);

    private async Task Comet(int damage, int hits)
    {
        FriezaBossVisuals.PlayPose(Creature, FriezaPose.Attack, 0.7f);
        FriezaBossVisuals.PlayDash(Creature, new Color(0.35f, 0.6f, 1f), 0.25f, 280f);
        FriezaBossVisuals.PlayEnergyBolts(
            Creature,
            LivingPlayerCreatures(),
            new Color(0.18f, 0.72f, 1.5f, 1f),
            new Color(1.5f, 0.18f, 0.16f, 1f),
            hits: hits,
            sizeMultiplier: 0.95f,
            arcHeight: 92f);
        await Attack(damage, hits, "vfx/vfx_attack_blunt");
    }
}
