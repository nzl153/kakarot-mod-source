using System;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using KakarotMod.KakarotCode.Extensions;

namespace KakarotMod.KakarotCode.Patches;

[HarmonyPatch(typeof(NEnergyCounter), "_Ready")]
public static class KakarotEnergyCounterColorPatch
{
    // 能量球是四星龙珠，贴图自带颜色，不再整体染金。
    private static readonly Color BurstTint = new("ffb347");

    private const string Orb1 = "res://images/ui/combat/energy_counters/kakarot/kakarot_orb_layer_1.png";
    private const string Orb2 = "res://images/ui/combat/energy_counters/kakarot/kakarot_orb_layer_2.png";
    private const string Orb3 = "res://images/ui/combat/energy_counters/kakarot/kakarot_orb_layer_3.png";
    private const string Orb4 = "res://images/ui/combat/energy_counters/kakarot/kakarot_orb_layer_4.png";
    private const string Orb5 = "res://images/ui/combat/energy_counters/kakarot/kakarot_orb_layer_5.png";

    public static void Postfix(NEnergyCounter __instance)
    {
        try
        {
            var player = Traverse.Create(__instance).Field("_player").GetValue<Player>();
            if (!player.IsKakarot())
            {
                return;
            }

            var backParticles = __instance.GetNodeOrNull<CpuParticles2D>("%BurstBack");
            var frontParticles = __instance.GetNodeOrNull<CpuParticles2D>("%BurstFront");

            ForceReplaceEnergyCounterTextures(__instance);

            if (backParticles != null)
            {
                backParticles.Color = BurstTint;
            }

            if (frontParticles != null)
            {
                frontParticles.Color = BurstTint;
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotEnergyCounterColorPatch.Postfix failed: {ex.Message}");
        }
    }

    private static void ForceReplaceEnergyCounterTextures(NEnergyCounter counter)
    {
        KakarotCounterVisualHelper.ReplaceTexture(counter, "Layers/Layer1", Orb1);
        KakarotCounterVisualHelper.ReplaceTexture(counter, "Layers/RotationLayers/Layer2", Orb2);
        KakarotCounterVisualHelper.ReplaceTexture(counter, "Layers/RotationLayers/Layer3", Orb3);
        KakarotCounterVisualHelper.ReplaceTexture(counter, "Layers/Layer4", Orb4);
        KakarotCounterVisualHelper.ReplaceTexture(counter, "Layers/Layer5", Orb5);
    }
}

[HarmonyPatch(typeof(NStarCounter), nameof(NStarCounter.Initialize))]
public static class KakarotStarCounterScalePatch
{
    public static void Postfix(NStarCounter __instance, Player player)
    {
        try
        {
            if (!player.IsKakarot())
            {
                return;
            }

            KakarotCounterVisualHelper.ApplyKakarotStarHoverTip(__instance);
            KakarotCounterVisualHelper.ReplaceStarTextures(__instance);
            __instance.Scale = new Vector2(0.62f, 0.62f);
            __instance.Position += new Vector2(0f, 16f);
            __instance.SetMeta("kakarot_star_scaled", true);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotStarCounterScalePatch.Postfix failed: {ex.Message}");
        }
    }
}

// Reused combat UI may skip Initialize; metadata keeps the process fallback one-shot.
[HarmonyPatch(typeof(NStarCounter), "_Process")]
public static class KakarotStarCounterScaleRuntimePatch
{
    public static void Postfix(NStarCounter __instance)
    {
        try
        {
            if (__instance.HasMeta("kakarot_star_scaled"))
            {
                return;
            }

            var player = Traverse.Create(__instance).Field("_player").GetValue<Player>();
            if (!player.IsKakarot())
            {
                return;
            }

            KakarotCounterVisualHelper.ApplyKakarotStarHoverTip(__instance);
            KakarotCounterVisualHelper.ReplaceStarTextures(__instance);
            __instance.Scale = new Vector2(0.62f, 0.62f);
            __instance.Position += new Vector2(0f, 16f);
            __instance.SetMeta("kakarot_star_scaled", true);
        }
        catch (Exception ex)
        {
            // 每帧都会进来，失败了下帧照样重试；日志每个计数器只打一次，免得刷屏。
            if (!__instance.HasMeta("kakarot_star_scale_logged"))
            {
                __instance.SetMeta("kakarot_star_scale_logged", true);
                GD.PrintErr($"[Kakarot][Vfx] KakarotStarCounterScaleRuntimePatch.Postfix failed: {ex.Message}");
            }
        }
    }
}

// 得气特效换成气弹聚气，原版那颗十字闪星删掉。
[HarmonyPatch(typeof(NStarCounter), "UpdateStarCount")]
public static class KakarotStarGainVfxPatch
{
    public static void Postfix(NStarCounter __instance, int oldCount, int newCount)
    {
        try
        {
            if (newCount <= oldCount)
            {
                return;
            }

            var player = Traverse.Create(__instance).Field("_player").GetValue<Player>();
            if (!player.IsKakarot())
            {
                return;
            }

            foreach (var child in __instance.GetChildren())
            {
                if (child is Node2D vfx && vfx.SceneFilePath.EndsWith("star_gain_vfx.tscn", StringComparison.OrdinalIgnoreCase))
                {
                    vfx.QueueFree();
                }
            }

            KakarotKiGainFx.Play(__instance);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotStarGainVfxPatch.Postfix failed: {ex.Message}");
        }
    }
}
