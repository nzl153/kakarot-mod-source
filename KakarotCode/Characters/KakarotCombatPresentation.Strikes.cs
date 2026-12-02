using System;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using KakarotMod.KakarotCode.Wild;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace KakarotMod.KakarotCode.Characters;

// 普通攻击牌的专属特效。巨猿火焰、撕裂步站着放（不前冲），其余在通用前冲上叠命中特效。
public static partial class KakarotCombatPresentation
{
    private const string GreatApeFlameCardId = "KAKAROTMOD-KAKAROT_GREAT_APE_FLAME";
    private const string RendingStepCardId = "KAKAROTMOD-KAKAROT_RENDING_STEP";
    private const string CriticalStrikeCardId = "KAKAROTMOD-KAKAROT_CRITICAL_STRIKE";
    private const string ComboCardId = "KAKAROTMOD-KAKAROT_COMBO";
    private const string MadFistCardId = "KAKAROTMOD-KAKAROT_MAD_FIST";
    private const string GreatApeTexturePath = "res://Kakarot/Images/Vfx/kakarot_great_ape.png";

    // 巨猿图（抠自巨猿火焰卡图）里张开的嘴在画布上的位置，换图要跟着改。
    private static readonly Vector2 GreatApeMouthUv = new(0.52f, 0.27f);

    private static bool IsStandingStrike(string cardEntryId) =>
        string.Equals(cardEntryId, GreatApeFlameCardId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(cardEntryId, RendingStepCardId, StringComparison.OrdinalIgnoreCase);

    // 站着放的两张：返回 true 表示已经接管，不走通用出拳。
    private static bool TryPlayStandingStrike(Player player, CardPlay cardPlay, string cardEntryId, Node visualsRoot, Sprite2D staticModel)
    {
        if (visualsRoot is not Node2D layer || !TryGetCreatureChestWorld(cardPlay.Target, out var chest))
        {
            return false;
        }

        var facing = staticModel.FlipH ? -1f : 1f;
        var height = staticModel.Texture.GetHeight() * staticModel.GlobalScale.Y;
        if (string.Equals(cardEntryId, GreatApeFlameCardId, StringComparison.OrdinalIgnoreCase))
        {
            PlaySfx(visualsRoot, AttackSfxNodeName, AttackSfxPath, -4f, true);
            PlayLeanTween(staticModel, player.Creature, facing);
            var ape = ResourceLoader.Exists(GreatApeTexturePath) ? ResourceLoader.Load<Texture2D>(GreatApeTexturePath) : null;
            if (ape != null)
            {
                KakarotGreatApeFx.Roar(layer, staticModel, ape, GreatApeMouthUv, chest, 0.42f);
            }
            else
            {
                var mouth = staticModel.GlobalPosition + new Vector2(facing * height * 0.09f, -height * 0.33f);
                KakarotStrikeFx.FlameBreath(layer, mouth, chest, 0.42f);
            }

            staticModel.GetTree().CreateTimer(0.5f).Timeout += () => PlayImpactFeedback(ShakeStrength.Weak, ShakeDuration.Normal, hitStop: false);
            return true;
        }

        PlaySfx(visualsRoot, AttackSfxNodeName, AttackSfxPath, -4f, true);
        BeginAfterimageVanish(player.Creature, staticModel);
        var posePath = KakarotFormVisuals.ResolveAttackPosePath(player.Creature);
        var pose = posePath != null ? ResourceLoader.Load<Texture2D>(posePath) : staticModel.Texture;
        var half = GetCreatureHalfWidth(cardPlay.Target);
        var restY = layer.ToGlobal(KakarotFormVisuals.GetRestTransform(player.Creature).Pos).Y;
        var tree = staticModel.GetTree();
        void Pass(float delay, bool towardRight, float tilt)
        {
            tree.CreateTimer(delay).Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(layer) || !GodotObject.IsInstanceValid(staticModel))
                {
                    return;
                }

                KakarotAfterimageFx.DashThrough(layer, pose, staticModel.GlobalScale, height, chest, half, towardRight, restY, AfterimageTint(player.Creature));
                tree.CreateTimer(0.05f).Timeout += () =>
                {
                    if (GodotObject.IsInstanceValid(layer))
                    {
                        KakarotStrikeFx.Crescent(layer, chest, height * 0.42f, towardRight, tilt);
                        PlayImpactFeedback(ShakeStrength.Weak, ShakeDuration.Short, hitStop: false);
                    }
                };
                ScheduleAfterimageReappear(staticModel, 0.45f);
            };
        }

        Pass(0.04f, facing > 0f, -18f);
        // 野性多砍一刀，从另一边折回来。
        if (KakarotWildHelper.HasWild(cardPlay.Card))
        {
            Pass(0.3f, facing < 0f, 16f);
        }

        return true;
    }

    private const string StrikeCardId = "KAKAROTMOD-KAKAROT_STRIKE";
    private const string ElbowStrikeCardId = "KAKAROTMOD-KAKAROT_ELBOW_STRIKE";
    private const string MonkeyFistCardId = "KAKAROTMOD-KAKAROT_MONKEY_FIST";
    private const string StompCardId = "KAKAROTMOD-KAKAROT_STOMP";
    private const string SavagePunchCardId = "KAKAROTMOD-KAKAROT_SAVAGE_PUNCH";
    private const string CoolMirrorCardId = "KAKAROTMOD-KAKAROT_COOL_MIRROR";

    private static readonly Color WildTint = new(1f, 0.55f, 0.3f);

    // 前冲类：在通用命中上叠每张牌自己的命中。loop 是第几下前冲（连击、狂拳、猴拳会冲好几下）。
    private static void TryPlayStrikeImpact(Player player, CardPlay cardPlay, string cardEntryId, Node visualsRoot, Sprite2D staticModel, int loops)
    {
        if (visualsRoot is not Node2D layer || string.IsNullOrEmpty(cardEntryId))
        {
            return;
        }

        var id = cardEntryId.ToUpperInvariant();
        var facing = staticModel.FlipH ? -1f : 1f;
        var height = staticModel.Texture.GetHeight() * staticModel.GlobalScale.Y;
        var target = cardPlay.Target;
        var tree = staticModel.GetTree();

        if (id == CoolMirrorCardId && target != null && TryGetCreatureChestWorld(target, out var mirrorAt))
        {
            var face = ResourceLoader.Load<Texture2D>(KakarotFormVisuals.ResolveIdleModelPath(player.Creature));
            var front = mirrorAt + new Vector2(-facing * (GetCreatureHalfWidth(target) * 0.6f + 20f), -10f);
            KakarotStrikeFx.Mirror(layer, front, facing, face, MeleeContactSeconds, MeleeContactSeconds + 0.16f);
            return;
        }

        if (id == StompCardId)
        {
            // 自己脚下一圈尘和冲击环，每个敌人脚下扬一点尘。
            var feet = staticModel.GlobalPosition + new Vector2(facing * 40f, height * 0.5f);
            tree.CreateTimer(MeleeContactSeconds).Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(layer))
                {
                    return;
                }

                KakarotFxKit.SpawnGroundRing(layer, layer.ToLocal(feet), new Color(0.95f, 0.85f, 0.65f, 0.6f), 220f, 0.28f);
                KakarotFxKit.SpawnGroundDust(layer, layer.ToLocal(feet), 8, 160f, new Color(0.84f, 0.77f, 0.66f, 0.26f), 0.6f);
                foreach (var enemy in ResolveKamehamehaImpactTargets(player, cardPlay))
                {
                    var node = NCombatRoom.Instance?.GetCreatureNode(enemy)?.Visuals;
                    if (node != null)
                    {
                        KakarotFxKit.SpawnGroundDust(layer, layer.ToLocal(node.GlobalPosition), 6, 120f, new Color(0.84f, 0.77f, 0.66f, 0.22f), 0.55f);
                    }
                }
            };
            return;
        }

        if (target == null)
        {
            return;
        }

        for (var i = 0; i < loops; i++)
        {
            var loop = i;
            tree.CreateTimer(MeleeContactSeconds + i * MeleeLoopSeconds).Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(layer) || !TryGetCreatureChestWorld(target, out var chest))
                {
                    return;
                }

                var jitter = new Vector2((GD.Randf() * 2f - 1f) * 30f, (GD.Randf() * 2f - 1f) * 40f);
                switch (id)
                {
                    case CriticalStrikeCardId:
                        KakarotStrikeFx.Critical(layer, chest, facing);
                        PlayImpactFeedback(ShakeStrength.Medium, ShakeDuration.Short, hitStop: true);
                        break;
                    case ComboCardId:
                        KakarotStrikeFx.Punch(layer, chest + jitter, facing, 1.35f);
                        break;
                    case MadFistCardId:
                        KakarotStrikeFx.Flurry(layer, chest, 2, 0.05f, facing);
                        break;
                    case StrikeCardId:
                        KakarotStrikeFx.Punch(layer, chest, facing, 0.9f);
                        break;
                    case MonkeyFistCardId:
                        KakarotStrikeFx.Punch(layer, chest + jitter * 0.6f, facing, 0.85f);
                        break;
                    case ElbowStrikeCardId:
                        KakarotStrikeFx.Punch(layer, chest, facing, 1f);
                        KakarotStrikeFx.Crescent(layer, chest, height * 0.2f, facing > 0f, 55f);
                        break;
                    case SavagePunchCardId:
                        KakarotStrikeFx.Punch(layer, chest, facing, 1.3f, WildTint);
                        for (var k = -1; k <= 1; k++)
                        {
                            KakarotStrikeFx.Crescent(layer, chest + new Vector2(k * 22f, 0f), height * 0.16f, facing > 0f, 25f, WildTint);
                        }

                        break;
                }
            };
        }
    }

    // 喷火前先往后一仰，再往前探身。
    private static void PlayLeanTween(Sprite2D staticModel, Creature creature, float facing)
    {
        var id = staticModel.GetInstanceId();
        StopIdle(staticModel);
        if (ActiveTweens.TryGetValue(id, out var running) && GodotObject.IsInstanceValid(running))
        {
            running.Kill();
        }

        var rest = KakarotFormVisuals.GetRestTransform(creature);
        var tween = staticModel.CreateTween();
        tween.TweenProperty(staticModel, "rotation", -0.07f * facing, 0.1f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(staticModel, "rotation", 0.06f * facing, 0.08f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenInterval(0.36f);
        tween.TweenProperty(staticModel, "rotation", 0f, 0.2f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Finished += () =>
        {
            ActiveTweens.Remove(id);
            StartIdleBreathing(staticModel, rest.Pos, rest.Scale);
        };
        ActiveTweens[id] = tween;
    }
}
