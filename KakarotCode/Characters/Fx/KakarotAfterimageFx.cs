using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 残像拳：本体原地留下残影后变淡，敌人四周不断闪出半透明的出拳残像，每一下带拖影和集中线。
public static class KakarotAfterimageFx
{
    public static readonly Color GhostTint = new(0.62f, 0.86f, 1f, 0.7f);

    // 残像从这些方向扑向敌人（相对敌人胸口，单位是立绘高度），依次轮换。
    private static readonly Vector2[] Approach =
    {
        new(-0.62f, 0.05f),
        new(0.6f, -0.08f),
        new(-0.48f, -0.42f),
        new(0.52f, 0.22f),
        new(-0.7f, -0.18f),
        new(0.45f, -0.4f),
    };

    // 本体刚消失的位置留一个残影，往后飘一点再散掉。
    public static void LeaveGhost(Node2D layer, Sprite2D model, Color? tint = null)
    {
        var ghost = MakeGhost(layer, model.Texture, model.GlobalScale, model.FlipH, 0.75f, tint);
        ghost.GlobalPosition = model.GlobalPosition;
        var back = model.FlipH ? 26f : -26f;
        var tw = ghost.CreateTween().SetParallel(true);
        tw.TweenProperty(ghost, "global_position", ghost.GlobalPosition + new Vector2(back, 0f), 0.32f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(ghost, "modulate:a", 0f, 0.32f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        KakarotFxKit.FreeLater(ghost, 0.36f);
    }

    // 一次出拳：残像从 index 对应的方向闪现、冲到敌人身前、打完散掉。
    // targetHalfWidth 是敌人身体半宽，体型大的敌人残像会站得更开，不压在它身上。
    // restY：悟空站着时立绘中心的高度。残像不能比这更低，不然脚会陷进地里（敌人大多比悟空矮）。
    public static void Strike(Node2D layer, Texture2D pose, Vector2 globalScale, float bodyHeight, Vector2 target, float targetHalfWidth, int index, float restY, Color? tint = null)
    {
        var dir = Approach[index % Approach.Length];
        var fromRight = dir.X > 0f;
        var push = new Vector2(Mathf.Sign(dir.X) * Mathf.Max(0f, targetHalfWidth - bodyHeight * 0.2f), 0f);
        var body = new Vector2(target.X, Mathf.Min(target.Y + bodyHeight * 0.1f, restY));
        var start = body + push + dir * bodyHeight;
        var hit = body + push + dir * bodyHeight * 0.42f;
        start.Y = Mathf.Min(start.Y, restY);
        hit.Y = Mathf.Min(hit.Y, restY);

        // 拖影：同一路径上落后一点的两份，越后越淡。
        for (var k = 2; k >= 0; k--)
        {
            var alpha = k == 0 ? 0.8f : 0.32f / k;
            var ghost = MakeGhost(layer, pose, globalScale, fromRight, alpha, tint);
            ghost.GlobalPosition = start;
            ghost.Modulate = new Color(ghost.Modulate, 0f);
            var lag = k * 0.025f;
            var tw = ghost.CreateTween();
            tw.TweenInterval(lag);
            tw.TweenProperty(ghost, "modulate:a", alpha, 0.03f);
            tw.Parallel().TweenProperty(ghost, "global_position", hit, 0.09f)
                .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenInterval(k == 0 ? 0.07f : 0f);
            tw.TweenProperty(ghost, "modulate:a", 0f, k == 0 ? 0.2f : 0.08f);
            tw.Parallel().TweenProperty(ghost, "global_position", hit + (start - hit) * 0.25f, 0.2f);
            KakarotFxKit.FreeLater(ghost, lag + 0.45f);
        }

        // 冲刺线：沿冲刺方向的几道细光。
        for (var i = 0; i < 3; i++)
        {
            var line = new Line2D
            {
                Width = 3f - i * 0.7f,
                DefaultColor = new Color(0.85f, 0.95f, 1f, 0.55f),
                Material = KakarotFxKit.Additive(),
                ZIndex = 30,
            };
            var offset = new Vector2(0f, (i - 1) * bodyHeight * 0.12f);
            line.AddPoint(start + offset);
            line.AddPoint(hit + offset);
            layer.AddChild(line);
            line.GlobalPosition = Vector2.Zero;
            line.GlobalScale = Vector2.One;
            var tw = line.CreateTween();
            tw.TweenProperty(line, "modulate:a", 0f, 0.16f).SetDelay(0.05f);
            KakarotFxKit.FreeLater(line, 0.25f);
        }

        layer.GetTree().CreateTimer(0.08f).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                ImpactLines(layer, target, bodyHeight * 0.55f);
            }
        };
    }

    // 穿身而过：残像从目标身前一闪冲到身后，留在那边背对着它，配合斩痕用。
    public static void DashThrough(Node2D layer, Texture2D pose, Vector2 globalScale, float bodyHeight, Vector2 target, float targetHalfWidth, bool towardRight, float restY, Color? tint = null)
    {
        var sign = towardRight ? 1f : -1f;
        var y = Mathf.Min(target.Y + bodyHeight * 0.1f, restY);
        var start = new Vector2(target.X - sign * (targetHalfWidth + bodyHeight * 0.55f), y);
        var end = new Vector2(target.X + sign * (targetHalfWidth + bodyHeight * 0.5f), y);
        for (var k = 2; k >= 0; k--)
        {
            var alpha = k == 0 ? 0.85f : 0.35f / k;
            var ghost = MakeGhost(layer, pose, globalScale, !towardRight, alpha, tint);
            ghost.GlobalPosition = start;
            ghost.Modulate = new Color(ghost.Modulate, 0f);
            var lag = k * 0.03f;
            var tw = ghost.CreateTween();
            tw.TweenInterval(lag);
            tw.TweenProperty(ghost, "modulate:a", alpha, 0.02f);
            tw.Parallel().TweenProperty(ghost, "global_position", end, 0.1f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenInterval(k == 0 ? 0.16f : 0f);
            tw.TweenProperty(ghost, "modulate:a", 0f, k == 0 ? 0.2f : 0.08f);
            KakarotFxKit.FreeLater(ghost, lag + 0.55f);
        }

        var streak = new Line2D
        {
            Width = 5f,
            DefaultColor = new Color(0.85f, 0.95f, 1f, 0.6f),
            Material = KakarotFxKit.Additive(),
            Points = new[] { start + new Vector2(0f, -bodyHeight * 0.1f), end + new Vector2(0f, -bodyHeight * 0.1f) },
            ZIndex = 30,
        };
        layer.AddChild(streak);
        streak.GlobalPosition = Vector2.Zero;
        streak.GlobalScale = Vector2.One;
        var st = streak.CreateTween();
        st.TweenProperty(streak, "modulate:a", 0f, 0.2f).SetDelay(0.06f);
        KakarotFxKit.FreeLater(streak, 0.3f);
    }

    // 命中集中线：从命中点向外射的短线，一闪即逝。
    public static void ImpactLines(Node2D layer, Vector2 at, float radius)
    {
        var holder = new Node2D { ZIndex = 32 };
        layer.AddChild(holder);
        holder.GlobalPosition = at;
        holder.GlobalScale = Vector2.One;
        const int count = 12;
        for (var i = 0; i < count; i++)
        {
            var angle = Mathf.Tau * i / count + (GD.Randf() - 0.5f) * 0.3f;
            var dir = Vector2.FromAngle(angle);
            var inner = radius * Mathf.Lerp(0.35f, 0.55f, GD.Randf());
            var line = new Line2D
            {
                Width = Mathf.Lerp(2f, 4.5f, GD.Randf()),
                DefaultColor = new Color(1f, 1f, 1f, 0.8f),
                Material = KakarotFxKit.Additive(),
                Points = new[] { dir * inner, dir * (inner + radius * Mathf.Lerp(0.35f, 0.6f, GD.Randf())) },
            };
            holder.AddChild(line);
        }

        var tw = holder.CreateTween().SetParallel(true);
        tw.TweenProperty(holder, "scale", new Vector2(1.35f, 1.35f), 0.14f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(holder, "modulate:a", 0f, 0.14f);
        KakarotFxKit.FreeLater(holder, 0.18f);
    }

    // 收招：本体从残影里显形，白色剪影一闪。
    public static void Reappear(Sprite2D model, float seconds)
    {
        var tw = model.CreateTween();
        tw.TweenProperty(model, "modulate:a", 1f, seconds).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        var flash = KakarotFxKit.CopyLook(model);
        flash.Material = KakarotFxKit.Silhouette(new Color(0.85f, 0.95f, 1f), 0.9f);
        model.AddChild(flash);
        var ft = flash.CreateTween();
        ft.TweenMethod(Callable.From<float>(v => ((ShaderMaterial)flash.Material).SetShaderParameter("amount", v)), 0.9f, 0f, 0.22f);
        KakarotFxKit.FreeLater(flash, 0.26f);
    }

    // tint 是当前形态的气色；普通形态不传，用冷色。
    private static Sprite2D MakeGhost(Node2D layer, Texture2D texture, Vector2 globalScale, bool flip, float alpha, Color? tint)
    {
        var ghost = new Sprite2D
        {
            Texture = texture,
            FlipH = flip,
            Modulate = new Color(tint is { } t ? Colors.White.Lerp(t, 0.3f) : GhostTint, alpha),
            ZIndex = 30,
        };
        // 冷色淡光描一圈，残像读起来是「气」而不是半透明贴纸。
        var glow = new Sprite2D
        {
            Texture = texture,
            FlipH = flip,
            Material = KakarotFxKit.Silhouette(tint ?? new Color(0.55f, 0.85f, 1f), 0.35f),
            Scale = new Vector2(1.04f, 1.03f),
            ShowBehindParent = true,
        };
        ghost.AddChild(glow);
        layer.AddChild(ghost);
        ghost.GlobalScale = globalScale;
        return ghost;
    }
}
