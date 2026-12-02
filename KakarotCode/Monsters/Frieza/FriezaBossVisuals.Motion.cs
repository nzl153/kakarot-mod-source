#nullable enable
using System.Linq;
using Godot;
using KakarotMod.KakarotCode.Monsters.Frieza.Fx;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace KakarotMod.KakarotCode.Monsters.Frieza;

public enum FriezaPose
{
    Beam,
    Cast,
    Strike,
    Attack,
}

// 弗利萨和基纽特战队出招时切动作图、冲到玩家面前再退回。
internal static partial class FriezaBossVisuals
{
    private const string PoseDir = "res://Kakarot/Images/Frieza/Poses/";
    private const string RestTextureMeta = "frieza_rest_texture";

    // 切到动作图，hold 秒后回到站立图。必须在发光束、弹道之前调用，起点要按动作图的手算。
    public static void PlayPose(Creature creature, FriezaPose pose, float hold)
    {
        TryVisual(() =>
        {
            if (GetStaticModel(creature) is not { } sprite || RestTexture(sprite) is not { } rest)
            {
                return;
            }

            string name = rest.ResourcePath.GetFile().GetBaseName();
            string suffix = pose == FriezaPose.Attack ? "attack" : pose.ToString().ToLowerInvariant();
            string path = PoseDir + name + "_" + suffix + ".png";
            if (!ResourceLoader.Exists(path))
            {
                return;
            }

            FriezaMotionFx.Pose(sprite, ResourceLoader.Load<Texture2D>(path), rest, hold);
        });
    }

    // 冲到第一个活着的玩家身前，停 hold 秒再退回。stopShort 是离玩家还剩多远。
    public static void PlayDash(Creature creature, Color trail, float hold, float stopShort = 230f)
    {
        TryVisual(() =>
        {
            if (GetVisualRoot(creature) is not { } root || GetStaticModel(creature) is not { } sprite || TargetX(creature) is not { } targetX)
            {
                return;
            }

            float dx = targetX + stopShort - root.GlobalPosition.X;
            if (dx >= -20f)
            {
                return;
            }

            FriezaMotionFx.Dash(root, sprite, new Vector2(dx / root.GlobalScale.X, 0f), 0.12f, hold, trail);
        });
    }

    // 瞬移到玩家身前：原地闪成剪影，hold 秒后闪回。
    public static void PlayBlink(Creature creature, Color trail, float hold, float stopShort = 230f)
    {
        TryVisual(() =>
        {
            if (GetVisualRoot(creature) is not { } root || GetStaticModel(creature) is not { } sprite || TargetX(creature) is not { } targetX)
            {
                return;
            }

            float dx = targetX + stopShort - root.GlobalPosition.X;
            FriezaMotionFx.Blink(root, sprite, new Vector2(dx / root.GlobalScale.X, 0f), hold, trail);
        });
    }

    private static float? TargetX(Creature creature)
    {
        var player = creature.CombatState?.Players.FirstOrDefault(static p => p.Creature.IsAlive);
        return player == null ? null : NCombatRoom.Instance?.GetCreatureNode(player.Creature)?.GlobalPosition.X;
    }

    // 动作图之间互相切时，回落的目标始终是站立图。阶段贴图换了就跟着换。
    private static Texture2D? RestTexture(Sprite2D sprite)
    {
        var current = sprite.Texture;
        if (current == null)
        {
            return null;
        }

        if (!current.ResourcePath.StartsWith(PoseDir))
        {
            sprite.SetMeta(RestTextureMeta, current);
            return current;
        }

        return sprite.HasMeta(RestTextureMeta) ? sprite.GetMeta(RestTextureMeta).As<Texture2D>() : null;
    }
}
