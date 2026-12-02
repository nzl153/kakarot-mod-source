using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace KakarotMod.KakarotCode.Characters;

// 聚气：只换成当前形态的集气姿势，身体不动；下沉弹起那套只留给真正的变身。
public static partial class KakarotCombatPresentation
{
    private static readonly HashSet<string> ChargePoseCardIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "KAKAROTMOD-KAKAROT_CHARGE_UP",
        "KAKAROTMOD-KAKAROT_KI_DIFFUSION",
        "KAKAROTMOD-KAKAROT_GOD_KI",
    };

    private const float ChargePoseSeconds = 1.1f;

    // 集气姿势期间的姿势序号；同形态变身卡会先摘再挂 Power，Refresh 靠它换掉姿势底下的站姿而不是打断姿势。
    private static readonly Dictionary<ulong, int> ChargePoseSerials = new();

    private static void TryPlayChargeMotion(Creature creature, Sprite2D staticModel, string cardEntryId)
    {
        if (!string.IsNullOrWhiteSpace(cardEntryId) && ChargePoseCardIds.Contains(cardEntryId))
        {
            PlayChargePose(creature, staticModel);
        }
    }

    private static void PlayChargePose(Creature creature, Sprite2D staticModel)
    {
        var posePath = KakarotFormVisuals.ResolveChargePosePath(creature);
        if (posePath == null)
        {
            return;
        }

        TrySwapToPose(creature, staticModel, posePath, ChargePoseSeconds);
        var id = staticModel.GetInstanceId();
        ChargePoseSerials[id] = PoseSerials.GetValueOrDefault(id);
    }

    internal static bool TryRetargetChargePose(Creature creature, Sprite2D staticModel, string modelPath)
    {
        var id = staticModel.GetInstanceId();
        if (!ChargePoseSerials.TryGetValue(id, out var serial)
            || !IsCurrentPose(id, serial)
            || !KamehamehaPoseOriginalTextures.ContainsKey(id))
        {
            ChargePoseSerials.Remove(id);
            return false;
        }

        var idle = ResourceLoader.Load<Texture2D>(modelPath);
        var posePath = KakarotFormVisuals.ResolveChargePosePath(creature);
        var pose = posePath != null ? ResourceLoader.Load<Texture2D>(posePath) : null;
        if (idle == null || pose == null)
        {
            return false;
        }

        KamehamehaPoseOriginalTextures[id] = idle;
        staticModel.Texture = pose;
        return true;
    }
}
