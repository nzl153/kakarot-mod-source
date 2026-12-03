using System;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using KakarotMod.KakarotCode.Powers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace KakarotMod.KakarotCode.Characters;

// 能力牌的常驻小特效：能力上身或回合开始时补挂一份，能力没了特效自己淡出。纯表现，不参与同步。
public static partial class KakarotCombatPresentation
{
    public static void EnsurePowerFx(Creature creature)
    {
        try
        {
            var staticModel = NCombatRoom.Instance?.GetCreatureNode(creature)?.Visuals?.GetNodeOrNull<Sprite2D>("StaticModel");
            if (staticModel?.Texture == null || staticModel.GetParent() is not Node2D layer)
            {
                return;
            }

            if (creature.HasPower<KakarotNimbusCloudPower>())
            {
                KakarotPowerFx.Ensure(layer, staticModel, KakarotPowerFxKind.Nimbus, () => creature.IsAlive && creature.HasPower<KakarotNimbusCloudPower>());
            }

            if (creature.HasPower<KakarotYouMadeMeMadPower>())
            {
                KakarotPowerFx.Ensure(layer, staticModel, KakarotPowerFxKind.AngerMark, () => creature.IsAlive && creature.HasPower<KakarotYouMadeMeMadPower>(),
                    () => ResolveEyeWorld(staticModel));
            }

            if (creature.HasPower<KakarotSaiyanAwakeningPower>())
            {
                KakarotPowerFx.Ensure(layer, staticModel, KakarotPowerFxKind.Awakening, () => creature.IsAlive && creature.HasPower<KakarotSaiyanAwakeningPower>());
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] power fx failed: {ex.Message}");
        }
    }
}
