using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace KakarotMod.KakarotCode.Characters;

// 变身卡：出牌时起 KakarotTransformFx，Power 结算后 Refresh 把新形态的贴图交给它，由它决定什么时候换上。
public static partial class KakarotCombatPresentation
{
    private static readonly System.Collections.Generic.Dictionary<ulong, KakarotAuraForm> TransformTargets = new();

    private static void TryBeginTransform(Creature creature, Sprite2D staticModel, string cardEntryId)
    {
        if (string.Equals(cardEntryId, KakarotAuraFormResolver.DaimaSs4AwakeningId, System.StringComparison.OrdinalIgnoreCase)
            || !KakarotAuraFormResolver.TryResolvePlayback(cardEntryId, creature, out var playback, out var target, out _))
        {
            return;
        }

        if (playback != KakarotAuraPlayback.Transform)
        {
            // 已经是这个形态了：变身卡当集气打。
            if (KakarotAuraFormResolver.IsFormCard(cardEntryId))
            {
                PlayChargePose(creature, staticModel);
            }

            return;
        }

        TryRestoreFromKamehamehaPose(staticModel);
        var id = staticModel.GetInstanceId();
        NextPoseSerial(id);
        StopIdle(staticModel);
        if (ActiveTweens.TryGetValue(id, out var running) && GodotObject.IsInstanceValid(running))
        {
            running.Kill();
        }

        ActiveTweens.Remove(id);
        var rest = KakarotFormVisuals.GetRestTransform(creature);
        var restrained = IsRestrainedForm(target);
        var posePath = KakarotFormVisuals.ResolveTransformPosePath(creature, restrained);
        var fx = KakarotTransformFx.Begin(
            staticModel,
            rest.Pos,
            rest.Scale,
            staticModel.Texture,
            posePath != null ? ResourceLoader.Load<Texture2D>(posePath) : null,
            restrained,
            KakarotAuraConfig.GetPalette(target).Primary);
        if (fx == null)
        {
            return;
        }

        TransformTargets[id] = target;

        fx.Flashed += () =>
        {
            if (!restrained)
            {
                PlayImpactFeedback(ShakeStrength.Medium, ShakeDuration.Short, hitStop: false);
            }

            KakarotAuraVfx.NotifyFormChangedDeferred(staticModel, creature);
        };
        fx.Finished += _ =>
        {
            if (!GodotObject.IsInstanceValid(staticModel))
            {
                return;
            }

            StartIdleBreathing(staticModel, rest.Pos, rest.Scale);
            KakarotAuraVfx.NotifyFormChangedDeferred(staticModel, creature);
        };
    }

    // Refresh 调用：变身演出进行中就把新贴图交给演出，返回 true 表示这次 Refresh 不要自己换图。
    internal static bool TryHandOffToTransform(Creature creature, Sprite2D staticModel, string modelPath)
    {
        var fx = staticModel.GetParent()?.GetNodeOrNull<KakarotTransformFx>(KakarotTransformFx.NodeName);
        if (fx == null || !fx.IsActive)
        {
            return false;
        }

        var newIdle = ResourceLoader.Load<Texture2D>(modelPath);
        if (newIdle != null && newIdle == fx.OldIdle)
        {
            // 先摘后挂 Power 时会短暂落回别的形态，又回到原形态就撤掉刚才收的目标。
            fx.ClearTarget();
        }
        else if (newIdle != null)
        {
            var posePath = KakarotFormVisuals.ResolveTransformPosePath(creature, fx.Restrained);
            var pose = posePath != null ? ResourceLoader.Load<Texture2D>(posePath) : null;
            var form = KakarotAuraFormResolver.ResolveCurrent(creature);
            var tint = KakarotAuraConfig.GetPalette(form).Primary;
            // 结算途中摘掉旧形态那一下（超赛→界王拳中间的普通形态）不当目标，直接从当前形态变过去。
            if (TransformTargets.TryGetValue(staticModel.GetInstanceId(), out var expected) && form != expected)
            {
                fx.SetPending(newIdle, pose, tint);
            }
            else
            {
                fx.SetTarget(newIdle, pose, tint);
            }
        }

        return true;
    }

    private static bool IsRestrainedForm(KakarotAuraForm form) =>
        form is KakarotAuraForm.SuperSaiyanGod or KakarotAuraForm.UltraInstinctOmen or KakarotAuraForm.PerfectUltraInstinct;

    internal static void InterruptTransform(Sprite2D staticModel)
    {
        if (staticModel != null && GodotObject.IsInstanceValid(staticModel))
        {
            staticModel.GetParent()?.GetNodeOrNull<KakarotTransformFx>(KakarotTransformFx.NodeName)?.FinishNow();
        }
    }
}
