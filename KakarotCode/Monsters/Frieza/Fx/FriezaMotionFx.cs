using Godot;
using KakarotMod.KakarotCode.Characters.Fx;

namespace KakarotMod.KakarotCode.Monsters.Frieza.Fx;

// 弗利萨和基纽特战队的出招动作：切姿势、冲刺残影、瞬移。只依赖 Godot，离线预览能直接跑。
public static class FriezaMotionFx
{
    private const string PoseSerialMeta = "frieza_pose_serial";

    // 切到动作图，hold 秒后切回 rest。切换那一下带一点挤压回弹，切回时旧姿势淡出。
    public static void Pose(Sprite2D sprite, Texture2D pose, Texture2D rest, float hold)
    {
        if (pose == null)
        {
            return;
        }

        var serial = (sprite.HasMeta(PoseSerialMeta) ? (int)sprite.GetMeta(PoseSerialMeta) : 0) + 1;
        sprite.SetMeta(PoseSerialMeta, serial);
        var baseScale = sprite.Scale;
        sprite.Texture = pose;
        sprite.Scale = baseScale * new Vector2(1.06f, 0.95f);
        var pop = sprite.CreateTween();
        pop.TweenProperty(sprite, "scale", baseScale, 0.14f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);

        sprite.GetTree().CreateTimer(hold).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(sprite) || (int)sprite.GetMeta(PoseSerialMeta) != serial || sprite.Texture != pose)
            {
                return;
            }

            if (sprite.GetParent() is Node2D parent)
            {
                var fade = KakarotFxKit.CopyLook(sprite);
                parent.AddChild(fade);
                fade.GlobalTransform = sprite.GlobalTransform;
                var tw = fade.CreateTween();
                tw.TweenProperty(fade, "modulate:a", 0f, 0.12f);
                KakarotFxKit.FreeLater(fade, 0.2f);
            }

            sprite.Texture = rest;
        };
    }

    // 冲到 offset 处停 hold 秒再退回，沿途留下几道带色残影。
    public static void Dash(Node2D root, Sprite2D sprite, Vector2 offset, float outSeconds, float hold, Color trail)
    {
        var home = root.Position;
        var tw = root.CreateTween();
        tw.TweenProperty(root, "position", home + offset, outSeconds).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(hold);
        tw.TweenProperty(root, "position", home, 0.22f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);

        if (root.GetParent() is not Node2D layer)
        {
            return;
        }

        for (var i = 0; i < 4; i++)
        {
            var k = i;
            root.GetTree().CreateTimer(outSeconds * k / 4f).Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(sprite))
                {
                    return;
                }

                var ghost = KakarotFxKit.CopyLook(sprite);
                ghost.Material = KakarotFxKit.Silhouette(trail, 0.45f);
                layer.AddChild(ghost);
                ghost.GlobalTransform = sprite.GlobalTransform;
                ghost.ZIndex = sprite.ZIndex - 1;
                ghost.Modulate = new Color(1f, 1f, 1f, 0.5f - k * 0.1f);
                var g = ghost.CreateTween();
                g.TweenProperty(ghost, "modulate:a", 0f, 0.22f);
                KakarotFxKit.FreeLater(ghost, 0.3f);
            };
        }
    }

    // 瞬移：原地留一道残影闪掉，人出现在 offset 处，停 hold 秒后再闪回来。
    public static void Blink(Node2D root, Sprite2D sprite, Vector2 offset, float hold, Color trail)
    {
        var home = root.Position;
        LeaveFlash(sprite, trail);
        root.Position = home + offset;
        root.GetTree().CreateTimer(hold).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(root))
            {
                return;
            }

            LeaveFlash(sprite, trail);
            root.Position = home;
        };
    }

    private static void LeaveFlash(Sprite2D sprite, Color trail)
    {
        if (sprite.GetParent()?.GetParent() is not Node2D layer)
        {
            return;
        }

        var ghost = KakarotFxKit.CopyLook(sprite);
        ghost.Material = KakarotFxKit.Silhouette(trail, 1f);
        layer.AddChild(ghost);
        ghost.GlobalTransform = sprite.GlobalTransform;
        var tw = ghost.CreateTween().SetParallel(true);
        tw.TweenProperty(ghost, "modulate:a", 0f, 0.18f);
        tw.TweenProperty(ghost, "scale", ghost.Scale * new Vector2(0.7f, 1.15f), 0.18f);
        KakarotFxKit.FreeLater(ghost, 0.25f);
    }
}
