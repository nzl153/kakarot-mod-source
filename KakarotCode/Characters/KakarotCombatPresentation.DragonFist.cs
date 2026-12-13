using System;
using System.Collections.Generic;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace KakarotMod.KakarotCode.Characters;

// 龙拳与神龙许愿共用立体神龙，许愿用绿龙。
public static partial class KakarotCombatPresentation
{
    private const string DragonFistBurstCardId = "KAKAROTMOD-KAKAROT_DRAGON_FIST_BURST";

    // 出拳姿势撑到龙咬中为止。
    private const float DragonFistPoseSeconds = 0.6f;

    // 太近的目标也留出盘身的空间。
    private const float DragonFistMinReach = 420f;

    // 这些是指定敌人的技能卡，走不到攻击分支，在 OnCardPlayed 中单独接入龙形演出。
    private static readonly HashSet<string> ShenronTargetedSkillCardIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "KAKAROTMOD-KAKAROT_SHENRON_WISH_POTION",
        "KAKAROTMOD-KAKAROT_SHENRON_SLAY",
    };

    // 仅攻击类愿望卡使用龙形，避免选牌 UI 遮挡技能演出。
    private static readonly HashSet<string> ShenronWishDragonCardIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "KAKAROTMOD-KAKAROT_SHENRON_WISH_CARD",
        "KAKAROTMOD-KAKAROT_SHENRON_WISH_WIN",
        "KAKAROTMOD-KAKAROT_DRAGON_BALL_WISH_MONEY",
    };

    // 出拳立绘里拳尖相对画布中心的位置，单位是立绘像素。小悟空和超四体型不同。
    private static Vector2 ResolveFistOffset(string posePath)
    {
        if (posePath.Contains("_daima_ss4_attack"))
        {
            return new Vector2(980f, -336f);
        }

        if (posePath.Contains("_daima_"))
        {
            return new Vector2(727f, 122f);
        }

        return posePath.Contains("_super_saiyan_1") || posePath.Contains("_super_saiyan_3") || posePath.Contains("_super_saiyan_blue")
            ? new Vector2(787f, -365f)
            : new Vector2(860f, -367f);
    }

    private static void TryPlayDragonFistVfx(Player player, CardPlay cardPlay, Node visualsRoot, Sprite2D staticModel, bool jade = false)
    {
        try
        {
            if (visualsRoot is not Node2D anchor || staticModel == null)
            {
                return;
            }

            Creature target = ResolvePrimaryBeamTarget(player, cardPlay);
            if (cardPlay.Target != null)
            {
                KakarotFormVisuals.RefreshFacingToTarget(player.Creature, cardPlay.Target);
            }

            float dir = staticModel.FlipH ? -1f : 1f;
            var offset = ResolveFistOffset(KakarotFormVisuals.ResolveAttackPosePath(player.Creature));
            Vector2 fist = staticModel.GlobalPosition + offset * staticModel.GlobalScale.Abs() * new Vector2(dir, 1f);

            // 咬在真正的目标身上，高度跟着目标走，但不斜得太厉害。
            float reach = 800f;
            float biteY = fist.Y;
            if (target != null && TryGetCreatureChestWorld(target, out Vector2 chest))
            {
                reach = Mathf.Max((chest.X - fist.X) * dir, DragonFistMinReach);
                biteY = Mathf.Clamp(chest.Y, fist.Y - 120f, fist.Y + 120f);
            }

            // 咬完继续冲到最远的敌人身后。
            float length = reach + KamehamehaBeamOvershoot;
            if (TryResolveFarthestBeamTargetX(player, staticModel, out float farthestX))
            {
                length = Mathf.Max(length, (farthestX - fist.X) * dir + KamehamehaBeamOvershoot);
            }

            KakarotDragonFistFx.Play(
                anchor,
                fist,
                fist + new Vector2(length * dir, 0f),
                new Vector2(fist.X + reach * dir, biteY),
                jade,
                () => PlayImpactFeedback(ShakeStrength.Strong, ShakeDuration.Normal, hitStop: true));
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Dragon fist failed: {ex}");
        }
    }
}
