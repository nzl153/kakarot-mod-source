using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using KakarotMod.KakarotCode.Extensions;

namespace KakarotMod.KakarotCode.Characters;

// 元气弹。
//
// 唯一一张有「举手聚气 → 投掷」两段立绘切换的牌，所以姿势切换和光点聚拢
// 必须对齐同一条时间轴，慢了会出现手已经放下、光点还在飞的穿帮。
public static partial class KakarotCombatPresentation
{
    private const string SpiritBombCardId = "KAKAROTMOD-KAKAROT_SPIRIT_BOMB";

    private const string SpiritBombRaisePosePath = "res://Kakarot/Images/Charui/kakarot_combat_model_spirit_bomb_raise_pose.png";

    private const string SpiritBombThrowPosePath = "res://Kakarot/Images/Charui/kakarot_combat_model_spirit_bomb_throw_pose.png";

    // 球、元气、爆炸都在这个脚本里，时间轴和下面几个常量一致。
    private const string SpiritBombFxPath = "res://Kakarot/Fx/spirit_bomb/spirit_bomb.gd";

    private const int SpiritBombMoteCount = 22;

    private const float SpiritBombGatherSeconds = 1.05f;

    // 后仰 + 前甩 + 飞行合计 0.44s，加汇聚正好 1.49s；改这里要同步卡牌里的 spiritBombImpactDelay。
    private const float SpiritBombWindupSeconds = 0.16f;

    private const float SpiritBombSweepSeconds = 0.06f;

    private const float SpiritBombFlightSeconds = 0.22f;

    private const float SpiritBombAftermathSeconds = 0.45f;

    private const float SpiritBombMoteMinRadius = 620f;

    private const float SpiritBombMoteMaxRadius = 1250f;

    public static void TryPlaySpiritBomb(Player player, CardPlay cardPlay)
    {
        try
        {
            if (!player.IsKakarot())
            {
                return;
            }

            var visualsRoot = NCombatRoom.Instance?.GetCreatureNode(player.Creature)?.Visuals;
            var staticModel = visualsRoot?.GetNodeOrNull<Sprite2D>("StaticModel");
            if (staticModel != null)
            {
                PlaySpiritBombVfx(player, cardPlay, visualsRoot, staticModel);
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Spirit bomb failed: {ex}");
        }
    }

    private static void PlaySpiritBombVfx(Player player, CardPlay cardPlay, Node visualsRoot, Sprite2D staticModel)
    {
        try
        {
            if (visualsRoot is not Node2D anchor || staticModel == null)
            {
                return;
            }

            if (cardPlay.Target != null)
            {
                KakarotFormVisuals.RefreshFacingToTarget(player.Creature, cardPlay.Target);
            }

            float dir = staticModel.FlipH ? -1f : 1f;
            float size = anchor.GlobalScale.Abs().Y;
            var enemies = ResolveSpiritBombEnemies(player, anchor.GlobalPosition.X, dir);

            // 砸在这排敌人正中间那个身上。
            var impactWorld = anchor.GlobalPosition + new Vector2(820f * dir, -158f) * size;
            if (enemies.Count > 0)
            {
                impactWorld = enemies[enemies.Count / 2].Bounds.GetGlobalRect().GetCenter() + new Vector2(0f, -8f);
            }

            // 举手贯穿「汇聚+成型」，投掷瞬间换成下挥，整段结束才复原成站姿。
            const float spiritBombPoseSeconds =
                SpiritBombGatherSeconds + SpiritBombWindupSeconds + SpiritBombSweepSeconds
                + SpiritBombFlightSeconds + SpiritBombAftermathSeconds;
            TrySwapToPose(player.Creature, staticModel, SpiritBombRaisePosePath, spiritBombPoseSeconds);

            var fx = (Node2D)GD.Load<GDScript>(SpiritBombFxPath).New();
            anchor.AddChild(fx);
            fx.Connect("landed", Callable.From(() =>
            {
                PlaySfx(visualsRoot, SpiritBombSfxNodeName, HitSfxPath, -2f, true);
                PlayImpactFeedback(ShakeStrength.Weak, ShakeDuration.Short, hitStop: false);
            }));
            fx.Connect("burst", Callable.From(() => PlayImpactFeedback(ShakeStrength.Medium, ShakeDuration.Short, hitStop: true)));
            fx.Call("play",
                staticModel.GlobalPosition + new Vector2(0f, -380f * size),
                impactWorld,
                anchor.GlobalPosition.Y,
                dir,
                size,
                staticModel,
                new Godot.Collections.Array(enemies.Select(visuals => Variant.From(visuals))),
                NCombatRoom.Instance.BackCombatVfxContainer,
                Callable.From(() => PlaySpiritBombThrowMotion(player.Creature, staticModel)));
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Spirit bomb failed: {ex}");
        }
    }

    internal static void WarmUpSpiritBomb(Node host) => GD.Load<GDScript>(SpiritBombFxPath).Call("warm_up", host);

    // 面前的敌人，从左到右；被夹击时不把身后的算进爆炸范围。
    private static List<NCreatureVisuals> ResolveSpiritBombEnemies(Player player, float selfX, float dir)
    {
        var room = NCombatRoom.Instance;
        var all = player.Creature.CombatState.HittableEnemies
            .Select(enemy => room.GetCreatureNode(enemy)?.Visuals)
            .Where(visuals => visuals != null)
            .OrderBy(visuals => visuals.GlobalPosition.X)
            .ToList();
        var ahead = all.Where(visuals => (visuals.GlobalPosition.X - selfX) * dir > 0f).ToList();
        return ahead.Count > 0 ? ahead : all;
    }

    // 举手图和推掌图之间没有中间帧：绕脚底后仰→前甩，甩到最前那一帧硬切推掌图，
    // 推掌图再从后仰角度接着转正，前后旋转方向连成一条弧。
    private static void PlaySpiritBombThrowMotion(Creature creature, Sprite2D staticModel)
    {
        try
        {
            if (creature == null || !GodotObject.IsInstanceValid(staticModel))
            {
                return;
            }

            var rest = KakarotFormVisuals.GetRestTransform(creature);
            float dir = staticModel.FlipH ? -1f : 1f;

            var id = staticModel.GetInstanceId();
            StopIdle(staticModel);
            if (ActiveTweens.TryGetValue(id, out var running) && GodotObject.IsInstanceValid(running))
            {
                running.Kill();
            }

            staticModel.Scale = rest.Scale;

            void Pose(float leanDegrees, float shift)
            {
                float lean = Mathf.DegToRad(leanDegrees) * dir;
                var feet = new Vector2(rest.Pos.X, 0f);
                staticModel.Rotation = lean;
                staticModel.Position = feet + (rest.Pos - feet).Rotated(lean) + new Vector2(shift * dir, 0f);
            }

            var motion = staticModel.CreateTween();
            motion.SetParallel(false);
            motion.SetPauseMode(Tween.TweenPauseMode.Process);

            motion.TweenMethod(Callable.From<float>(p => Pose(-7f * p, -12f * p)), 0f, 1f, SpiritBombWindupSeconds)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.Out);

            motion.TweenMethod(
                    Callable.From<float>(p => Pose(Mathf.Lerp(-7f, 12f, p), Mathf.Lerp(-12f, 8f, p))),
                    0f,
                    1f,
                    SpiritBombSweepSeconds)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.In);

            motion.TweenCallback(Callable.From(() =>
            {
                var throwTex = ResourceLoader.Load<Texture2D>(SpiritBombThrowPosePath);
                if (throwTex != null)
                {
                    // 只换贴图，不动复原簿记——原始站姿已由 TrySwapToPose 记下。
                    staticModel.Texture = throwTex;
                }
            }));

            motion.TweenMethod(
                    Callable.From<float>(p => Pose(Mathf.Lerp(-10f, 0f, p), Mathf.Lerp(8f, 32f, p))),
                    0f,
                    1f,
                    0.11f)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);

            motion.TweenMethod(Callable.From<float>(p => Pose(0f, 32f * (1f - p))), 0f, 1f, 0.34f)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.Out);

            motion.Finished += () =>
            {
                staticModel.Rotation = 0f;
                staticModel.Position = rest.Pos;
                ActiveTweens.Remove(id);
                StartIdleBreathing(staticModel, rest.Pos, rest.Scale);
            };

            ActiveTweens[id] = motion;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Spirit bomb throw motion failed: {ex.Message}");
        }
    }

    private static void SpawnSpiritBombMotes(Node2D anchor, Vector2 gatherWorld)
    {
        for (int i = 0; i < SpiritBombMoteCount; i++)
        {
            float angle = Mathf.Pi * (0.08f + 0.84f * GD.Randf());
            float radius = Mathf.Lerp(SpiritBombMoteMinRadius, SpiritBombMoteMaxRadius, GD.Randf());
            var from = gatherWorld + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            var mote = CreateRadialGlowSprite(0.9f, 0f);
            float size = Mathf.Lerp(0.035f, 0.075f, GD.Randf());
            mote.Scale = new Vector2(size, size);
            mote.Modulate = new Color(1f, 1f, 1f, 0f);
            mote.ZIndex = 29;
            anchor.AddChild(mote);
            mote.GlobalPosition = from;

            float delay = GD.Randf() * (SpiritBombGatherSeconds * 0.55f);
            float travel = Mathf.Lerp(0.42f, 0.62f, GD.Randf());

            var moteTween = mote.CreateTween();
            moteTween.SetParallel(false);
            moteTween.TweenInterval(delay);
            moteTween.TweenProperty(mote, "modulate:a", 1f, 0.10);
            moteTween.Parallel().TweenProperty(mote, "global_position", gatherWorld, travel)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
            moteTween.TweenProperty(mote, "modulate:a", 0f, 0.08);
            moteTween.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(mote))
                {
                    mote.QueueFree();
                }
            }));
        }
    }
}
