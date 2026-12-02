using System;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace KakarotMod.KakarotCode.Characters;

// 破坏：站着伸掌，演出本体在 Fx/KakarotDestructionFx。由卡牌的 BeforeDamage 调起，伤害在命中那一下结算。
public static partial class KakarotCombatPresentation
{
    private const string DestructionCardId = "KAKAROTMOD-KAKAROT_DESTRUCTION";
    private const string DestructionChargeSfxPath = "res://Kakarot/Audio/sfx/frieza/supernova_charge.wav";
    private const string DestructionImpactSfxPath = "res://Kakarot/Audio/sfx/frieza/black_flash.wav";

    public static void PlayDestruction(Player player, CardPlay cardPlay)
    {
        try
        {
            var target = cardPlay.Target;
            var visualsRoot = NCombatRoom.Instance?.GetCreatureNode(player?.Creature)?.Visuals;
            var staticModel = visualsRoot?.GetNodeOrNull<Sprite2D>("StaticModel");
            var enemyVisuals = NCombatRoom.Instance?.GetCreatureNode(target)?.Visuals;
            if (visualsRoot is not Node2D layer || staticModel?.Texture == null || enemyVisuals == null
                || !TryGetCreatureChestWorld(target, out var chest))
            {
                return;
            }

            TrySwapToKamehamehaPose(player.Creature, staticModel, KakarotDestructionFx.ImpactSeconds + 0.35f);
            PlaySfx(visualsRoot, "DestructionSfx", DestructionChargeSfxPath, -6f, true);

            var facing = staticModel.FlipH ? -1f : 1f;
            // 换成龟派姿势后按姿势图量掌心（和离线预览同一套比例）。
            var poseSize = staticModel.Texture.GetSize() * staticModel.GlobalScale.Abs();
            var palm = staticModel.GlobalPosition + new Vector2(facing * poseSize.X * 0.36f, -poseSize.Y * 0.12f);
            var size = new Vector2(GetCreatureHalfWidth(target) * 2f, enemyVisuals.Bounds.Size.Y * enemyVisuals.GlobalScale.Y);

            KakarotDestructionFx.Play(layer, palm, chest, size, enemyVisuals, NCombatRoom.Instance.Background, () =>
            {
                PlaySfx(visualsRoot, "DestructionSfx", DestructionImpactSfxPath, -3f, true);
                PlayImpactFeedback(ShakeStrength.Strong, ShakeDuration.Normal, hitStop: true);
            });
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Destruction failed: {ex}");
        }
    }
}
