using System;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 破坏（破壊）：站着伸掌，亮紫的气缠住目标收紧，命中那一下打击帧 + 光柱冲天 + 往外炸开的气屑。
// 和其他大招一个调子：全是发光的气，不用黑烟、不慢慢染色，背景只轻轻压一下。
// 伤害在 ImpactSeconds 结算（卡牌那边 BeforeDamage 等这么久）。
public static class KakarotDestructionFx
{
    public const float ImpactSeconds = 0.82f;

    private static readonly Color Core = new(0.86f, 0.45f, 1f);
    private static readonly Color Deep = new(0.36f, 0.06f, 0.55f);
    private static readonly Color Pink = new(1f, 0.55f, 0.9f);
    private static readonly Color DimTo = new(0.8f, 0.76f, 0.86f);

    private static int _dimDepth;
    private static Color _dimOriginal = Colors.White;

    // palm：伸出的手心；chest：目标中心；size：目标包围盒；target：目标的显示节点（染色用，可空）；
    // dim：要压暗的背景（可空）；onImpact：命中那一帧的回调（震屏等）。
    public static void Play(Node2D layer, Vector2 palm, Vector2 chest, Vector2 size, CanvasItem target, CanvasItem dim, Action onImpact)
    {
        var tree = layer.GetTree();
        if (tree == null)
        {
            return;
        }

        var holder = new Node2D { Name = "KakarotDestructionFx", ZIndex = 41 };
        layer.AddChild(holder);
        holder.GlobalTransform = Transform2D.Identity;

        Dim(dim, tree);
        Sigil(holder, palm);
        Converge(holder, palm, chest, size);
        Aura(holder, chest, size);
        Tighten(holder, chest, size);
        Crackle(holder, chest, size);

        tree.CreateTimer(ImpactSeconds).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(holder))
            {
                return;
            }

            KakarotImpactFrame.Play(holder, 0.9f);
            onImpact?.Invoke();
            Erase(holder, chest, size);
            Flash(target);
        };

        KakarotFxKit.FreeLater(holder, ImpactSeconds + 1.4f);
    }

    // 背景轻轻压一下，命中后马上亮回来。叠放时只记第一次的原色。
    private static void Dim(CanvasItem dim, SceneTree tree)
    {
        if (dim == null || !GodotObject.IsInstanceValid(dim))
        {
            return;
        }

        if (_dimDepth++ == 0)
        {
            _dimOriginal = dim.Modulate;
        }

        var tw = dim.CreateTween();
        tw.TweenProperty(dim, "modulate", _dimOriginal * DimTo, 0.22f).SetTrans(Tween.TransitionType.Sine);
        tree.CreateTimer(ImpactSeconds + 0.1f).Timeout += () =>
        {
            if (--_dimDepth > 0 || !GodotObject.IsInstanceValid(dim))
            {
                return;
            }

            var back = dim.CreateTween();
            back.TweenProperty(dim, "modulate", _dimOriginal, 0.3f).SetTrans(Tween.TransitionType.Sine);
        };
    }

    // 掌心一团紫光，外面一圈环一次次往里收。
    private static void Sigil(Node2D holder, Vector2 palm)
    {
        var glow = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Position = palm, Modulate = new Color(Core, 0f), Scale = Vector2.One * 0.3f };
        holder.AddChild(glow);
        var core = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Position = palm, Modulate = new Color(1f, 0.9f, 1f, 0f), Scale = Vector2.One * 0.12f };
        holder.AddChild(core);

        var tw = glow.CreateTween().SetParallel(true);
        tw.TweenProperty(glow, "modulate:a", 0.95f, 0.12f);
        tw.TweenProperty(glow, "scale", Vector2.One * 1.15f, ImpactSeconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        tw.TweenProperty(glow, "modulate:a", 0f, 0.3f).SetDelay(ImpactSeconds);
        var tc = core.CreateTween().SetParallel(true);
        tc.TweenProperty(core, "modulate:a", 1f, 0.12f);
        tc.TweenProperty(core, "scale", Vector2.One * 0.42f, ImpactSeconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        tc.TweenProperty(core, "modulate:a", 0f, 0.2f).SetDelay(ImpactSeconds);

        for (var i = 0; i < 3; i++)
        {
            var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Position = palm, Modulate = new Color(Core, 0f), Scale = Vector2.One * 1.6f };
            holder.AddChild(ring);
            var delay = 0.06f + i * 0.22f;
            var tr = ring.CreateTween().SetParallel(true);
            tr.TweenProperty(ring, "modulate:a", 0.85f, 0.06f).SetDelay(delay);
            tr.TweenProperty(ring, "scale", Vector2.One * 0.2f, 0.26f).SetDelay(delay).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tr.TweenProperty(ring, "modulate:a", 0f, 0.06f).SetDelay(delay + 0.22f);
            KakarotFxKit.FreeLater(ring, delay + 0.4f);
        }

        KakarotFxKit.FreeLater(glow, ImpactSeconds + 0.4f);
        KakarotFxKit.FreeLater(core, ImpactSeconds + 0.3f);
    }

    // 亮紫的气从四周被吸到目标身上。
    private static void Converge(Node2D holder, Vector2 palm, Vector2 chest, Vector2 size)
    {
        var reach = Mathf.Max(size.X, size.Y) * 0.6f + 220f;
        for (var i = 0; i < 26; i++)
        {
            var angle = Mathf.Tau * i / 26f + GD.Randf() * 0.25f;
            var from = chest + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.8f) * reach * Mathf.Lerp(0.7f, 1.15f, GD.Randf());
            var wisp = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = KakarotFxKit.Additive(),
                Modulate = new Color(Core.Lerp(Pink, GD.Randf()), 0f),
                Position = from,
                Rotation = (chest - from).Angle(),
                Scale = new Vector2(0.9f, 0.16f) * Mathf.Lerp(0.7f, 1.2f, GD.Randf()),
            };
            holder.AddChild(wisp);
            var delay = 0.05f + GD.Randf() * 0.4f;
            var life = Mathf.Lerp(0.28f, 0.38f, GD.Randf());
            var tw = wisp.CreateTween().SetParallel(true);
            tw.TweenProperty(wisp, "modulate:a", 0.9f, 0.08f).SetDelay(delay);
            tw.TweenProperty(wisp, "position", chest, life).SetDelay(delay).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
            tw.TweenProperty(wisp, "modulate:a", 0f, 0.06f).SetDelay(delay + life - 0.05f);
            KakarotFxKit.FreeLater(wisp, delay + life + 0.05f);
        }
    }

    // 目标脚下往上卷的紫色气焰，越到命中越密。
    private static void Aura(Node2D holder, Vector2 chest, Vector2 size)
    {
        var halfW = Mathf.Max(size.X * 0.5f, 60f);
        var halfH = Mathf.Max(size.Y * 0.5f, 80f);
        for (var i = 0; i < 48; i++)
        {
            var t = i / 48f;
            var delay = 0.08f + Mathf.Pow(t, 0.7f) * (ImpactSeconds - 0.2f);
            var x = (GD.Randf() * 2f - 1f) * halfW * 0.9f;
            var tongue = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = KakarotFxKit.Additive(),
                Modulate = new Color(Deep.Lerp(Core, 0.4f + GD.Randf() * 0.6f), 0f),
                Position = chest + new Vector2(x, halfH * Mathf.Lerp(0.5f, 0.95f, GD.Randf())),
                Scale = new Vector2(0.34f, 0.9f) * Mathf.Lerp(0.6f, 1.2f, GD.Randf()),
            };
            holder.AddChild(tongue);
            var rise = halfH * Mathf.Lerp(1.1f, 1.9f, GD.Randf());
            var life = Mathf.Lerp(0.42f, 0.6f, GD.Randf());
            var tw = tongue.CreateTween().SetParallel(true);
            tw.TweenProperty(tongue, "modulate:a", 0.85f, 0.1f).SetDelay(delay);
            tw.TweenProperty(tongue, "position", tongue.Position + new Vector2(-x * 0.35f, -rise), life).SetDelay(delay).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(tongue, "scale", tongue.Scale * new Vector2(0.4f, 1.3f), life).SetDelay(delay);
            tw.TweenProperty(tongue, "modulate:a", 0f, life * 0.5f).SetDelay(delay + life * 0.5f);
            KakarotFxKit.FreeLater(tongue, delay + life + 0.05f);
        }
    }

    // 目标身上噼啪的紫色电弧，越靠近命中越频。
    private static void Crackle(Node2D holder, Vector2 chest, Vector2 size)
    {
        var halfW = Mathf.Max(size.X * 0.5f, 60f);
        var halfH = Mathf.Max(size.Y * 0.5f, 80f);
        for (var i = 0; i < 10; i++)
        {
            var delay = 0.25f + Mathf.Sqrt(i / 10f) * (ImpactSeconds - 0.3f);
            var start = chest + new Vector2((GD.Randf() * 2f - 1f) * halfW, (GD.Randf() * 2f - 1f) * halfH);
            var dir = Vector2.FromAngle(GD.Randf() * Mathf.Tau);
            var len = Mathf.Lerp(50f, 110f, GD.Randf());
            var points = new Vector2[6];
            for (var k = 0; k < points.Length; k++)
            {
                var along = start + dir * len * k / (points.Length - 1);
                points[k] = along + dir.Orthogonal() * (k == 0 || k == points.Length - 1 ? 0f : (GD.Randf() * 2f - 1f) * 16f);
            }

            var bolt = new Line2D { Points = points, Width = 3f, DefaultColor = new Color(1f, 0.82f, 1f, 0f), Material = KakarotFxKit.Additive(), JointMode = Line2D.LineJointMode.Sharp };
            holder.AddChild(bolt);
            var tw = bolt.CreateTween();
            tw.TweenInterval(delay);
            tw.TweenProperty(bolt, "default_color:a", 1f, 0.02f);
            tw.TweenInterval(0.05f);
            tw.TweenProperty(bolt, "default_color:a", 0f, 0.06f);
            KakarotFxKit.FreeLater(bolt, delay + 0.15f);
        }
    }

    // 命中前一圈大环从外往里勒紧，给打击帧做预备。
    private static void Tighten(Node2D holder, Vector2 chest, Vector2 size)
    {
        var start = (Mathf.Max(size.X, size.Y) * 0.5f + 180f) / 64f;
        var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Position = chest, Modulate = new Color(Core, 0f), Scale = Vector2.One * start };
        holder.AddChild(ring);
        var tw = ring.CreateTween().SetParallel(true);
        tw.TweenProperty(ring, "modulate:a", 1f, 0.12f).SetDelay(ImpactSeconds - 0.34f);
        tw.TweenProperty(ring, "scale", Vector2.One * 0.25f, 0.34f).SetDelay(ImpactSeconds - 0.34f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
        KakarotFxKit.FreeLater(ring, ImpactSeconds);
    }

    // 命中：过曝闪一下马上还原。目标可能当场死亡被释放，所以每步都验活。
    private static void Flash(CanvasItem target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target))
        {
            return;
        }

        var tw = target.CreateTween();
        tw.TweenProperty(target, "modulate", new Color(2.2f, 1.6f, 2.6f), 0.04f);
        tw.TweenProperty(target, "modulate", Colors.White, 0.22f).SetTrans(Tween.TransitionType.Sine);
    }

    // 命中：光柱冲天 + 爆点 + 冲击环，亮色气屑往外炸开。
    private static void Erase(Node2D holder, Vector2 chest, Vector2 size)
    {
        var halfW = Mathf.Max(size.X * 0.5f, 60f);
        var halfH = Mathf.Max(size.Y * 0.5f, 80f);
        var ground = chest + new Vector2(0f, halfH);

        var pillar = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Position = chest + new Vector2(0f, -halfH * 0.6f), Modulate = Core, Scale = new Vector2(halfW / 64f * 1.5f, 0.5f) };
        holder.AddChild(pillar);
        var pillarCore = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Position = pillar.Position, Modulate = new Color(1f, 0.92f, 1f), Scale = new Vector2(halfW / 64f * 0.55f, 0.5f) };
        holder.AddChild(pillarCore);
        foreach (var (sprite, width) in new[] { (pillar, 1.5f), (pillarCore, 0.55f) })
        {
            var tw = sprite.CreateTween().SetParallel(true);
            tw.TweenProperty(sprite, "scale", new Vector2(halfW / 64f * width, 1400f / 128f), 0.12f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(sprite, "position:y", chest.Y - 700f, 0.12f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(sprite, "scale:x", 0.02f, 0.5f).SetDelay(0.14f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            tw.TweenProperty(sprite, "modulate:a", 0f, 0.5f).SetDelay(0.14f);
            KakarotFxKit.FreeLater(sprite, 0.7f);
        }

        var flash = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Position = chest, Modulate = new Color(1f, 0.85f, 1f), Scale = Vector2.One * 0.5f };
        holder.AddChild(flash);
        var tf = flash.CreateTween().SetParallel(true);
        tf.TweenProperty(flash, "scale", Vector2.One * (halfH / 64f * 1.9f), 0.12f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tf.TweenProperty(flash, "modulate:a", 0f, 0.3f).SetDelay(0.05f);
        KakarotFxKit.FreeLater(flash, 0.4f);

        var shock = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Position = chest, Modulate = Core, Scale = Vector2.One * 0.6f };
        holder.AddChild(shock);
        var ts = shock.CreateTween().SetParallel(true);
        ts.TweenProperty(shock, "scale", Vector2.One * (halfH * 2.4f / 64f), 0.36f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        ts.TweenProperty(shock, "modulate:a", 0f, 0.4f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        KakarotFxKit.FreeLater(shock, 0.45f);

        KakarotFxKit.SpawnGroundRing(holder, ground, new Color(Core, 0.9f), halfW * 3.5f, 0.45f);
        KakarotFxKit.SpawnGroundDust(holder, ground, 10, halfW * 2.4f, new Color(0.85f, 0.7f, 0.95f, 0.3f), 0.6f);

        // 气屑：拉长的光条沿径向炸开，偏向上方，读作「被一击打爆」。
        for (var i = 0; i < 36; i++)
        {
            var angle = -Mathf.Pi / 2f + (GD.Randf() * 2f - 1f) * Mathf.Pi * 0.8f;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.85f);
            var dist = Mathf.Lerp(halfH * 1.2f, halfH * 3f, GD.Randf());
            var spark = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = KakarotFxKit.Additive(),
                Modulate = Core.Lerp(i % 3 == 0 ? Colors.White : Pink, GD.Randf() * 0.7f),
                Position = chest + dir * halfW * 0.3f,
                Rotation = dir.Angle(),
                Scale = new Vector2(0.75f, 0.09f) * Mathf.Lerp(0.6f, 1.3f, GD.Randf()),
            };
            holder.AddChild(spark);
            var life = Mathf.Lerp(0.3f, 0.55f, GD.Randf());
            var tw = spark.CreateTween().SetParallel(true);
            tw.TweenProperty(spark, "position", chest + dir * dist, life).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "scale:x", 0.08f, life).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenProperty(spark, "modulate:a", 0f, life * 0.5f).SetDelay(life * 0.5f);
            KakarotFxKit.FreeLater(spark, life + 0.05f);
        }

        // 余光：几颗亮点慢慢升起淡掉，收尾不至于一下全空。
        for (var i = 0; i < 14; i++)
        {
            var mote = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = KakarotFxKit.Additive(),
                Modulate = new Color(Pink.Lerp(Colors.White, GD.Randf() * 0.5f), 0f),
                Position = chest + new Vector2((GD.Randf() * 2f - 1f) * halfW, (GD.Randf() * 2f - 1f) * halfH * 0.8f),
                Scale = Vector2.One * Mathf.Lerp(0.06f, 0.14f, GD.Randf()),
            };
            holder.AddChild(mote);
            var delay = 0.08f + GD.Randf() * 0.15f;
            var life = Mathf.Lerp(0.5f, 0.8f, GD.Randf());
            var tw = mote.CreateTween().SetParallel(true);
            tw.TweenProperty(mote, "modulate:a", 0.9f, 0.06f).SetDelay(delay);
            tw.TweenProperty(mote, "position:y", mote.Position.Y - Mathf.Lerp(80f, 180f, GD.Randf()), life).SetDelay(delay).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(mote, "modulate:a", 0f, life * 0.6f).SetDelay(delay + life * 0.4f);
            KakarotFxKit.FreeLater(mote, delay + life + 0.05f);
        }
    }
}
