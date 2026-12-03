using System;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 三张招牌招式：自爆（以自己为圆心炸开）、舍我其谁（燃血后横扫全场的气浪）、天地贯穿拳（从地面直冲天顶的光柱）。
public static class KakarotSignatureFx
{
    // 自爆从开始攒气到炸开的时间，卡牌要等这么久再结算伤害。
    public const float SelfDestructBlastSeconds = 0.62f;

    // 舍我其谁的气浪从出拳到扫过敌人大约用时，伤害在这之后结算。
    public const float WaveHitSeconds = 0.2f;

    private static Texture2D _beam;
    private static Texture2D _streak;

    // 横向渐变的条带：两边透明、中间亮，竖着拉长就是光柱。
    private static Texture2D Beam => _beam ??= new GradientTexture2D
    {
        Gradient = new Gradient
        {
            Offsets = new[] { 0f, 0.3f, 0.5f, 0.7f, 1f },
            Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0) },
        },
        Width = 64,
        Height = 4,
    };

    // 速度线：尾部透明、头部亮。
    private static Texture2D Streak => _streak ??= new GradientTexture2D
    {
        Gradient = new Gradient
        {
            Offsets = new[] { 0f, 0.8f, 1f },
            Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.9f), new Color(1, 1, 1, 0) },
        },
        Width = 64,
        Height = 4,
    };

    private static Node2D NewHolder(Node2D layer, int z)
    {
        var holder = new Node2D { ZIndex = z };
        layer.AddChild(holder);
        holder.GlobalPosition = Vector2.Zero;
        holder.GlobalScale = Vector2.One;
        return holder;
    }

    private static Sprite2D Glow(Node2D parent, Vector2 at, Color color, Vector2 scale, int z = 0)
    {
        var s = new Sprite2D
        {
            Texture = KakarotFxKit.SoftDot,
            Material = KakarotFxKit.Additive(),
            Modulate = color,
            Position = at,
            Scale = scale,
            ZIndex = z,
        };
        parent.AddChild(s);
        return s;
    }

    // 底边中点为锚的竖条，scale.y 增长就是往上长。
    private static Sprite2D Pillar(Node2D parent, Vector2 bottom, float width, float height, Color color, int z)
    {
        var s = new Sprite2D
        {
            Texture = Beam,
            Material = KakarotFxKit.Additive(),
            Centered = false,
            Offset = new Vector2(-32f, -4f),
            Modulate = color,
            Position = bottom,
            Scale = new Vector2(width / 64f, height / 4f),
            ZIndex = z,
        };
        parent.AddChild(s);
        return s;
    }

    private static void Ray(Node2D parent, Vector2 from, float angle, float length, float width, Color color, float delay, float grow, float life)
    {
        var s = new Sprite2D
        {
            Texture = Streak,
            Material = KakarotFxKit.Additive(),
            Centered = false,
            Offset = new Vector2(0f, -2f),
            Modulate = new Color(color, 0f),
            Position = from,
            Rotation = angle,
            Scale = new Vector2(0.01f, width / 4f),
        };
        parent.AddChild(s);
        var tw = s.CreateTween().SetParallel(true);
        tw.TweenProperty(s, "modulate:a", color.A, 0.04f).SetDelay(delay);
        tw.TweenProperty(s, "scale:x", length / 64f, grow).SetDelay(delay).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(s, "scale:y", 0.01f, life).SetDelay(delay + grow).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        tw.TweenProperty(s, "modulate:a", 0f, life).SetDelay(delay + grow);
        KakarotFxKit.FreeLater(s, delay + grow + life + 0.05f);
    }

    private static void Sparks(Node2D parent, Vector2 at, int count, Color color, float baseAngle, float spread, float speedMin, float speedMax, float life, float gravity, float size = 1f)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = baseAngle + (GD.Randf() * 2f - 1f) * spread;
            var dir = Vector2.FromAngle(angle);
            var speed = Mathf.Lerp(speedMin, speedMax, GD.Randf());
            var l = life * Mathf.Lerp(0.6f, 1f, GD.Randf());
            var dot = Glow(parent, at, color, Vector2.One * Mathf.Lerp(0.05f, 0.13f, GD.Randf()) * size, 2);
            var end = at + dir * speed * l + new Vector2(0f, 0.5f * gravity * l * l);
            var tw = dot.CreateTween().SetParallel(true);
            tw.TweenProperty(dot, "position", end, l).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(dot, "modulate:a", 0f, l * 0.6f).SetDelay(l * 0.4f);
            KakarotFxKit.FreeLater(dot, l + 0.05f);
        }
    }

    // ── 自爆 ──────────────────────────────────────────────
    // 先把全身的气往里收：剪影越闪越快、光从身体里裂出来、脚下碎石浮起；
    // 到点炸成一个吞没全场的光球，冲击环一路推到敌人那边，最后剩烟尘和落下的火星。
    public static void SelfDestruct(Node2D layer, Sprite2D model, Vector2 center, Vector2 ground, float reach, Color core, Color edge, Action onBlast)
    {
        var holder = NewHolder(layer, 30);
        var T = SelfDestructBlastSeconds;

        // 剪影闪：间隔越来越短，读作「快压不住了」。
        var flash = KakarotFxKit.CopyLook(model);
        flash.Material = KakarotFxKit.Silhouette(new Color(1f, 0.97f, 0.85f), 1f);
        flash.Modulate = new Color(1, 1, 1, 0);
        model.AddChild(flash);
        var ft = flash.CreateTween();
        var t = 0f;
        foreach (var gap in new[] { 0.16f, 0.12f, 0.09f, 0.07f, 0.06f })
        {
            var peak = Mathf.Lerp(0.35f, 0.85f, t / T);
            ft.TweenProperty(flash, "modulate:a", peak, gap * 0.45f);
            ft.TweenProperty(flash, "modulate:a", peak * 0.25f, gap * 0.55f);
            t += gap;
        }

        ft.TweenProperty(flash, "modulate:a", 1f, Mathf.Max(0.02f, T - t));
        ft.TweenProperty(flash, "modulate:a", 0f, 0.25f);
        ft.TweenCallback(Callable.From(() => flash.QueueFree()));

        // 身上的气团慢慢胀亮。
        var aura = Glow(holder, center, new Color(edge, 0.25f), Vector2.One * 2.4f, -1);
        var at = aura.CreateTween().SetParallel(true);
        at.TweenProperty(aura, "modulate:a", 0.85f, T).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        at.TweenProperty(aura, "scale", Vector2.One * 3.4f, T).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);

        // 四周的气往身上收。
        for (var i = 0; i < 64; i++)
        {
            var delay = GD.Randf() * (T - 0.22f);
            var angle = GD.Randf() * Mathf.Tau;
            var from = center + Vector2.FromAngle(angle) * Mathf.Lerp(170f, 300f, GD.Randf());
            var dot = Glow(holder, from, new Color(core, 0f), Vector2.One * Mathf.Lerp(0.1f, 0.22f, GD.Randf()), 1);
            var tw = dot.CreateTween().SetParallel(true);
            tw.TweenProperty(dot, "modulate:a", 1f, 0.06f).SetDelay(delay);
            tw.TweenProperty(dot, "position", center, 0.22f).SetDelay(delay).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenProperty(dot, "modulate:a", 0f, 0.05f).SetDelay(delay + 0.18f);
            KakarotFxKit.FreeLater(dot, delay + 0.26f);
        }

        // 光从身体里裂出来，一道接一道。
        for (var i = 0; i < 9; i++)
        {
            var delay = Mathf.Lerp(0.18f, T - 0.04f, i / 8f);
            var angle = Mathf.Tau * i / 9f + GD.Randf() * 0.5f;
            Ray(holder, center, angle, Mathf.Lerp(130f, 230f, GD.Randf()), Mathf.Lerp(8f, 14f, GD.Randf()), new Color(1f, 0.98f, 0.9f, 1f), delay, 0.08f, T - delay + 0.05f);
        }

        // 脚下亮起一圈，碎石先浮起来。
        var pool = Glow(holder, ground, new Color(edge, 0f), new Vector2(3f, 0.7f), -2);
        pool.CreateTween().TweenProperty(pool, "modulate:a", 0.7f, T);
        KakarotFxKit.FreeLater(pool, T + 0.05f);
        KakarotFxKit.SpawnDebris(holder, ground, 14, 120f, 70f, T + 0.1f, 0.3f);

        layer.GetTree().CreateTimer(T).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(holder))
            {
                return;
            }

            onBlast?.Invoke();
            aura.QueueFree();

            // 白芯一闪。
            var white = Glow(holder, center, new Color(1f, 1f, 0.95f, 1f), Vector2.One * 1.5f, 3);
            var wt = white.CreateTween().SetParallel(true);
            wt.TweenProperty(white, "scale", Vector2.One * 6f, 0.2f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            wt.TweenProperty(white, "modulate:a", 0f, 0.32f).SetDelay(0.06f);

            // 光球：横向吞到敌人那边，竖向压一点，看起来是贴地炸开的穹顶。
            var dome = Glow(holder, center + new Vector2(0f, 30f), new Color(edge.Lerp(core, 0.35f), 0.7f), Vector2.One * 2f, 1);
            // 穹顶刚好罩到敌人那边，不铺满全屏（他不喜欢全屏闪）。
            var end = reach * 0.62f / 64f;
            var dt = dome.CreateTween().SetParallel(true);
            dt.TweenProperty(dome, "scale", new Vector2(end, end * 0.62f), 0.42f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            dt.TweenProperty(dome, "modulate:a", 0f, 0.6f).SetDelay(0.12f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);

            // 两道冲击环：一道立着往外推，一道贴地跑得更远。
            var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(core, 1f), Position = center, Scale = Vector2.One * 0.6f, ZIndex = 2 };
            holder.AddChild(ring);
            var rt = ring.CreateTween().SetParallel(true);
            rt.TweenProperty(ring, "scale", Vector2.One * reach * 0.42f / 58f, 0.4f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            rt.TweenProperty(ring, "modulate:a", 0f, 0.4f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
            KakarotFxKit.SpawnGroundRing(holder, ground, new Color(core, 0.9f), reach * 1.1f, 0.45f);

            // 放射光束和火星。
            for (var i = 0; i < 16; i++)
            {
                var angle = Mathf.Tau * i / 16f + GD.Randf() * 0.3f;
                Ray(holder, center, angle, Mathf.Lerp(260f, 520f, GD.Randf()), Mathf.Lerp(8f, 16f, GD.Randf()), new Color(core, 0.85f), 0f, 0.12f, 0.3f);
            }

            Sparks(holder, center, 46, core, -Mathf.Pi / 2f, Mathf.Pi, 300f, 900f, 0.9f, 700f, 1.2f);

            // 烟尘：暖灰，贴地往两边滚，留一会儿再散。
            KakarotFxKit.SpawnGroundDust(holder, ground, 22, reach * 0.8f, new Color(0.86f, 0.78f, 0.66f, 0.55f), 1.3f);
            KakarotFxKit.SpawnDebris(holder, ground, 18, 160f, 240f, 0.9f, 0.05f);
        };

        KakarotFxKit.FreeLater(holder, T + 2f);
    }

    // ── 舍我其谁 ───────────────────────────────────────────
    // 燃血：身上先迸出血红的气，转成金色爆气（只有第一下）。
    public static void BurnBlood(Node2D layer, Vector2 center, float bodyHeight, Color gold)
    {
        var holder = NewHolder(layer, 29);
        var blood = new Color(1f, 0.22f, 0.18f);
        Sparks(holder, center, 18, blood, -Mathf.Pi / 2f, Mathf.Pi * 0.45f, 160f, 420f, 0.45f, 500f, 1.1f);

        // 竖长的爆气，从红烧到金。
        var flare = Glow(holder, center + new Vector2(0f, bodyHeight * 0.08f), new Color(blood, 0f), new Vector2(1.6f, 2.2f) * bodyHeight / 360f, -1);
        var tw = flare.CreateTween();
        tw.TweenProperty(flare, "modulate:a", 0.85f, 0.06f);
        tw.Parallel().TweenProperty(flare, "scale", new Vector2(2.6f, 5.2f) * bodyHeight / 360f, 0.22f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.Parallel().TweenProperty(flare, "modulate", new Color(gold, 0.85f), 0.2f).SetDelay(0.06f);
        tw.TweenProperty(flare, "modulate:a", 0f, 0.3f);
        KakarotFxKit.FreeLater(holder, 0.8f);
    }

    // 空拳打出一道立着的月牙气浪，贴着地横扫过去，后面拖速度线、地上划出一道亮痕。
    // second 是半血时的追加一击：更红、更大、更快。
    public static void Wave(Node2D layer, Vector2 fist, float facing, float groundY, float reach, float bodyHeight, Color core, Color edge, bool second)
    {
        var holder = NewHolder(layer, 31);
        var size = bodyHeight / 360f * (second ? 1.25f : 1f);
        var travel = second ? 0.34f : 0.42f;
        var height = bodyHeight * 1.15f * (second ? 1.2f : 1f);
        var startX = fist.X;
        var endX = fist.X + facing * reach;
        var midY = Mathf.Min(fist.Y, groundY - height * 0.5f);

        // 出拳点一爆。
        var pop = Glow(holder, fist, new Color(core, 1f), Vector2.One * 0.6f * size, 3);
        var pt = pop.CreateTween().SetParallel(true);
        pt.TweenProperty(pop, "scale", Vector2.One * 2.4f * size, 0.14f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        pt.TweenProperty(pop, "modulate:a", 0f, 0.2f);

        // 月牙：外弧 + 内弧围出来的弯刀形，凸面朝前。
        var front = new Node2D { Position = new Vector2(startX, midY), Scale = new Vector2(facing, 1f) };
        holder.AddChild(front);
        Polygon2D Crescent(float thick, Color color, int z)
        {
            const int n = 18;
            var pts = new Vector2[n * 2];
            for (var i = 0; i < n; i++)
            {
                var a = Mathf.Lerp(-1.2f, 1.2f, i / (float)(n - 1));
                pts[i] = new Vector2(Mathf.Cos(a) * height * 0.4f, Mathf.Sin(a) * height * 0.5f);
                var inner = thick * Mathf.Cos(a * 1.25f);
                pts[n * 2 - 1 - i] = new Vector2(Mathf.Cos(a) * height * 0.4f - inner, Mathf.Sin(a) * height * 0.46f);
            }

            var poly = new Polygon2D { Polygon = pts, Color = color, Material = KakarotFxKit.Additive(), ZIndex = z };
            front.AddChild(poly);
            return poly;
        }

        Crescent(90f * size, new Color(edge, 0.5f), 0);
        Crescent(48f * size, new Color(core.Lerp(edge, 0.3f), 0.85f), 1);
        Crescent(18f * size, new Color(1f, 1f, 0.95f, 1f), 2);
        // 月牙后面拖一团压扁的光，读作「整面气墙」而不是一道细线。
        Glow(front, new Vector2(-height * 0.2f, 0f), new Color(edge, 0.4f), new Vector2(height / 55f, height / 95f), -1);
        Glow(front, new Vector2(-height * 0.05f, 0f), new Color(core, 0.35f), new Vector2(height / 120f, height / 110f), -1);

        front.Modulate = new Color(1, 1, 1, 0);
        var ftw = front.CreateTween().SetParallel(true);
        ftw.TweenProperty(front, "modulate:a", 1f, 0.05f);
        ftw.TweenProperty(front, "position:x", endX, travel).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        ftw.TweenProperty(front, "scale", new Vector2(facing * 1.15f, 1.12f), travel);
        ftw.TweenProperty(front, "modulate:a", 0f, 0.14f).SetDelay(travel - 0.06f);

        // 速度线：跟在气浪后面。
        for (var i = 0; i < 22; i++)
        {
            var delay = GD.Randf() * travel * 0.7f;
            var y = midY + (GD.Randf() * 2f - 1f) * height * 0.42f;
            var x = Mathf.Lerp(startX, endX, Mathf.Clamp(delay / travel + 0.15f, 0f, 1f));
            var len = Mathf.Lerp(120f, 260f, GD.Randf()) * size;
            var angle = facing > 0f ? Mathf.Pi : 0f;
            Ray(holder, new Vector2(x, y), angle, len, Mathf.Lerp(2f, 5f, GD.Randf()), new Color(core, 0.8f), delay, 0.06f, 0.22f);
        }

        // 地上的亮痕和一路扬起的尘。
        var scar = new Line2D { Width = 6f * size, DefaultColor = new Color(core, 0.9f), Material = KakarotFxKit.Additive(), ZIndex = -1 };
        scar.AddPoint(new Vector2(startX, groundY));
        scar.AddPoint(new Vector2(startX, groundY));
        holder.AddChild(scar);
        holder.CreateTween().TweenMethod(Callable.From<float>(p => scar.SetPointPosition(1, new Vector2(Mathf.Lerp(startX, endX, 1f - (1f - p) * (1f - p)), groundY))), 0f, 1f, travel);
        var st = scar.CreateTween();
        st.TweenInterval(travel);
        st.TweenProperty(scar, "modulate:a", 0f, 0.35f);
        for (var i = 1; i <= 5; i++)
        {
            var k = i / 5f;
            var p = 1f - Mathf.Sqrt(1f - k);
            var x = Mathf.Lerp(startX, endX, k);
            layer.GetTree().CreateTimer(travel * p).Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(holder))
                {
                    KakarotFxKit.SpawnGroundDust(holder, new Vector2(x, groundY), 4, 70f * size, new Color(0.86f, 0.8f, 0.68f, 0.45f), 0.6f);
                }
            };
        }

        KakarotFxKit.FreeLater(holder, travel + 1f);
    }

    // ── 天地贯穿拳 ─────────────────────────────────────────
    // 上勾拳命中后，一道光柱从敌人脚下直冲到屏幕顶：顶上炸开一圈像云被捅穿的环，
    // 脚下地面裂开、碎石跟着光柱往上飞；光柱停一会儿再捏细收掉，不是淡出。
    public static void HeavenPiercing(Node2D layer, Vector2 chest, float groundY, float topY, float halfWidth, Color core, Color edge)
    {
        var holder = NewHolder(layer, 31);
        var w = Mathf.Clamp(halfWidth, 60f, 160f);
        var bottom = new Vector2(chest.X, groundY);
        var height = groundY - topY + 120f;

        // 上勾拳：竖着往上划的月牙 + 命中一爆。
        KakarotStrikeFx.Crescent(layer, chest + new Vector2(-12f, 10f), w * 1.1f, true, -72f, core);
        var hit = Glow(holder, chest, new Color(1f, 1f, 0.95f, 1f), Vector2.One * 0.8f, 4);
        var ht = hit.CreateTween().SetParallel(true);
        ht.TweenProperty(hit, "scale", Vector2.One * 3.2f, 0.16f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        ht.TweenProperty(hit, "modulate:a", 0f, 0.24f);

        // 三层光柱：外晕、中层、白芯。
        var layers = new[]
        {
            (Width: w * 3.8f, Color: new Color(edge, 0.55f), Z: 0),
            (Width: w * 1.7f, Color: new Color(core.Lerp(edge, 0.25f), 0.9f), Z: 1),
            (Width: w * 0.55f, Color: new Color(1f, 1f, 0.96f, 1f), Z: 2),
        };
        const float rise = 0.12f;
        const float hold = 0.45f;
        const float pinch = 0.22f;
        foreach (var (width, color, z) in layers)
        {
            var p = Pillar(holder, bottom, width, 1f, color, z);
            var full = height / 4f;
            var tw = p.CreateTween();
            tw.TweenProperty(p, "scale:y", full, rise).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            // 停留时轻微抖宽度，像能量在涌。
            for (var i = 0; i < 6; i++)
            {
                tw.TweenProperty(p, "scale:x", width / 64f * (i % 2 == 0 ? 1.12f : 0.94f), hold / 6f);
            }

            tw.TweenProperty(p, "scale:x", 0.01f, pinch).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            tw.TweenCallback(Callable.From(() => p.QueueFree()));
        }

        // 顶上：被捅穿的云环 + 横向的光。
        var topAt = new Vector2(chest.X, topY + 40f);
        layer.GetTree().CreateTimer(rise * 0.8f).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(holder))
            {
                return;
            }

            var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(core, 1f), Position = topAt, Scale = new Vector2(0.8f, 0.2f), ZIndex = 2 };
            holder.AddChild(ring);
            var rt = ring.CreateTween().SetParallel(true);
            rt.TweenProperty(ring, "scale", new Vector2(9f, 2f), 0.5f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            rt.TweenProperty(ring, "modulate:a", 0f, 0.5f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
            var cap = Glow(holder, topAt, new Color(core, 0.9f), new Vector2(4f, 1.6f), 1);
            var ct = cap.CreateTween().SetParallel(true);
            ct.TweenProperty(cap, "scale", new Vector2(8f, 2.4f), 0.3f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            ct.TweenProperty(cap, "modulate:a", 0f, 0.45f);
            Ray(holder, topAt, 0f, 420f, 10f, new Color(core, 0.8f), 0f, 0.12f, 0.3f);
            Ray(holder, topAt, Mathf.Pi, 420f, 10f, new Color(core, 0.8f), 0f, 0.12f, 0.3f);
        };

        // 脚下：冲击环、裂缝、碎石和气流跟着往上冲。
        KakarotFxKit.SpawnGroundRing(holder, bottom, new Color(core, 0.9f), w * 3.2f, 0.4f);
        for (var i = 0; i < 6; i++)
        {
            var crack = new Line2D { Width = 4f, DefaultColor = new Color(core, 0.9f), Material = KakarotFxKit.Additive(), ZIndex = -1 };
            var dir = i % 2 == 0 ? 1f : -1f;
            var p = bottom;
            crack.AddPoint(p);
            for (var k = 0; k < 4; k++)
            {
                p += new Vector2(dir * Mathf.Lerp(24f, 46f, GD.Randf()), Mathf.Lerp(-6f, 6f, GD.Randf()) + (i / 2) * 3f);
                crack.AddPoint(p);
            }

            holder.AddChild(crack);
            var ct = crack.CreateTween();
            ct.TweenInterval(rise + hold);
            ct.TweenProperty(crack, "modulate:a", 0f, 0.5f);
        }

        KakarotFxKit.SpawnDebris(holder, bottom, 22, w * 0.9f, Mathf.Min(height * 0.6f, 520f), 0.8f, 0.12f);
        Sparks(holder, bottom + new Vector2(0f, -20f), 40, core, -Mathf.Pi / 2f, 0.12f, 700f, 1500f, 0.6f, 0f, 1.1f);
        Sparks(holder, chest, 16, core, -Mathf.Pi / 2f, 0.6f, 300f, 700f, 0.5f, 600f);

        // 收尾：火星从上面慢慢落下来。
        layer.GetTree().CreateTimer(rise + hold).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(holder))
            {
                for (var i = 0; i < 18; i++)
                {
                    var from = new Vector2(chest.X + (GD.Randf() * 2f - 1f) * w * 0.8f, Mathf.Lerp(topY + 60f, groundY - 120f, GD.Randf()));
                    Sparks(holder, from, 1, core, Mathf.Pi / 2f, 0.3f, 20f, 60f, 0.8f, 120f, 0.8f);
                }
            }
        };

        KakarotFxKit.FreeLater(holder, rise + hold + pinch + 1.2f);
    }

    // ── 气扩散 ─────────────────────────────────────────────
    // 人站着不动：身上一圈圈散出金色气浪，气化成光点飘出去，弯一下落到每张手牌上。
    // targets 是手牌在战斗层里的位置；每张牌第一粒光点落下时回调 onArrive(第几张)。
    public static void KiDiffusion(Node2D layer, Vector2 center, float bodyHeight, Vector2[] targets, Color core, Color edge, Action<int> onArrive)
    {
        var holder = NewHolder(layer, 30);
        var size = bodyHeight / 360f;

        var flare = Glow(holder, center, new Color(edge, 0f), Vector2.One * 2.2f * size, -1);
        var ft = flare.CreateTween();
        ft.TweenProperty(flare, "modulate:a", 0.6f, 0.1f);
        ft.Parallel().TweenProperty(flare, "scale", Vector2.One * 3.4f * size, 0.3f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        ft.TweenProperty(flare, "modulate:a", 0f, 0.4f);

        // 三圈软气浪，一圈比一圈淡。
        for (var i = 0; i < 3; i++)
        {
            var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(core, 0f), Position = center, Scale = Vector2.One * 0.5f * size };
            holder.AddChild(ring);
            var rt = ring.CreateTween().SetParallel(true);
            var delay = i * 0.1f;
            rt.TweenProperty(ring, "modulate:a", 0.8f - i * 0.2f, 0.04f).SetDelay(delay);
            rt.TweenProperty(ring, "scale", Vector2.One * (3.6f + i * 0.8f) * size, 0.55f).SetDelay(delay).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            rt.TweenProperty(ring, "modulate:a", 0f, 0.45f).SetDelay(delay + 0.1f);
        }

        // 往四周飘散的细光点，读作「扩散」。
        Sparks(holder, center, 24, core, -Mathf.Pi / 2f, Mathf.Pi, 120f, 320f, 0.7f, -40f);

        // 每张牌分几粒光点，先往外飘再弯过去。
        for (var c = 0; c < targets.Length; c++)
        {
            var card = c;
            var target = targets[c];
            const int motes = 7;
            for (var m = 0; m < motes; m++)
            {
                var delay = 0.12f + card * 0.05f + m * 0.04f;
                var travel = Mathf.Lerp(0.42f, 0.55f, GD.Randf());
                var start = center + new Vector2((GD.Randf() * 2f - 1f) * 30f, (GD.Randf() * 2f - 1f) * 50f) * size;
                var bend = (start + target) * 0.5f + new Vector2((GD.Randf() * 2f - 1f) * 220f, -Mathf.Lerp(160f, 320f, GD.Randf()));
                var dot = Glow(holder, start, new Color(core, 0f), Vector2.One * Mathf.Lerp(0.16f, 0.26f, GD.Randf()), 2);
                var tail = Glow(holder, start, new Color(edge, 0f), Vector2.One * 0.42f, 1);
                var tw = dot.CreateTween().SetParallel(true);
                tw.TweenProperty(dot, "modulate:a", 1f, 0.05f).SetDelay(delay);
                tw.TweenProperty(tail, "modulate:a", 0.75f, 0.05f).SetDelay(delay);
                tw.TweenMethod(Callable.From<float>(t =>
                {
                    var a = start.Lerp(bend, t);
                    var b = bend.Lerp(target, t);
                    dot.Position = a.Lerp(b, t);
                    var lag = Mathf.Max(0f, t - 0.1f);
                    tail.Position = start.Lerp(bend, lag).Lerp(bend.Lerp(target, lag), lag);
                }), 0f, 1f, travel).SetDelay(delay).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
                tw.TweenProperty(dot, "modulate:a", 0f, 0.06f).SetDelay(delay + travel);
                tw.TweenProperty(tail, "modulate:a", 0f, 0.06f).SetDelay(delay + travel);
                if (m == 0)
                {
                    layer.GetTree().CreateTimer(delay + travel).Timeout += () => onArrive?.Invoke(card);
                }
            }
        }

        KakarotFxKit.FreeLater(holder, 0.12f + targets.Length * 0.05f + 1.4f);
    }

    // 光点落到牌上：一团金光加一道十字星芒。parent 可以是 UI 控件，画在牌上面。
    public static void CardGlint(CanvasItem parent, Vector2 at, Color core)
    {
        var node = new Node2D { Position = at, ZIndex = 10 };
        parent.AddChild(node);
        var glow = Glow(node, Vector2.Zero, new Color(core, 0.9f), Vector2.One * 0.6f);
        var gt = glow.CreateTween().SetParallel(true);
        gt.TweenProperty(glow, "scale", Vector2.One * 2.6f, 0.25f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        gt.TweenProperty(glow, "modulate:a", 0f, 0.35f);
        for (var i = 0; i < 4; i++)
        {
            Ray(node, Vector2.Zero, Mathf.Pi / 2f * i, 70f, 5f, new Color(1f, 1f, 0.95f, 0.9f), 0f, 0.1f, 0.22f);
        }

        KakarotFxKit.FreeLater(node, 0.6f);
    }
}
