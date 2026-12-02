using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 几张普通攻击牌的专属特效：巨猿火焰的火柱、撕裂步的斩痕、连击/狂拳的连打、暴击的爆点。
public static class KakarotStrikeFx
{
    private static readonly Color[] FireRamp =
    {
        new(1f, 0.97f, 0.8f),
        new(1f, 0.78f, 0.25f),
        new(1f, 0.42f, 0.08f),
        new(0.75f, 0.12f, 0.04f),
    };

    // 火柱：从嘴边喷到目标，火团沿路越滚越大、由白黄变橙红，后面跟一层暗烟；落点炸开，余火往上窜。
    public static void FlameBreath(Node2D layer, Vector2 from, Vector2 to, float seconds, float size = 1f)
    {
        var holder = new Node2D { ZIndex = 32 };
        layer.AddChild(holder);
        holder.GlobalPosition = Vector2.Zero;
        holder.GlobalScale = Vector2.One;
        var dir = (to - from).Normalized();
        var normal = new Vector2(-dir.Y, dir.X);
        var length = from.DistanceTo(to);
        const int count = 72;
        for (var i = 0; i < count; i++)
        {
            var delay = seconds * i / count;
            var travel = Mathf.Lerp(0.28f, 0.36f, GD.Randf());
            var spread = Mathf.Lerp(18f, 70f, GD.Randf()) * size;
            var side = (GD.Randf() * 2f - 1f) * spread;
            var end = to + normal * side * 0.6f + dir * GD.Randf() * 40f;
            var smoke = i % 4 == 3;
            var puff = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = smoke ? null : KakarotFxKit.Additive(),
                Modulate = smoke ? new Color(0.18f, 0.14f, 0.13f, 0f) : new Color(FireRamp[0], 0f),
                Position = from + normal * side * 0.08f,
                Scale = Vector2.One * Mathf.Lerp(0.32f, 0.45f, GD.Randf()) * size,
                ZIndex = smoke ? -1 : 0,
            };
            holder.AddChild(puff);
            var grow = Mathf.Lerp(0.9f, 1.5f, GD.Randf()) * Mathf.Clamp(length / 600f, 0.7f, 1.3f) * size;
            var tw = puff.CreateTween().SetParallel(true);
            tw.TweenProperty(puff, "modulate:a", smoke ? 0.45f : 0.85f / Mathf.Sqrt(size), 0.04f).SetDelay(delay);
            tw.TweenProperty(puff, "position", end, travel).SetDelay(delay).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(puff, "scale", Vector2.One * grow, travel).SetDelay(delay);
            if (!smoke)
            {
                tw.TweenMethod(Callable.From<float>(p => puff.Modulate = new Color(Ramp(p), puff.Modulate.A)), 0f, 1f, travel).SetDelay(delay);
            }

            tw.TweenProperty(puff, "modulate:a", 0f, 0.16f).SetDelay(delay + travel - 0.06f);
        }

        layer.GetTree().CreateTimer(0.3f).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(holder))
            {
                FireBurst(holder, to);
            }
        };
        KakarotFxKit.FreeLater(holder, seconds + 1.4f);
    }

    private static Color Ramp(float p)
    {
        var scaled = p * (FireRamp.Length - 1);
        var i = Mathf.Clamp((int)scaled, 0, FireRamp.Length - 2);
        return FireRamp[i].Lerp(FireRamp[i + 1], scaled - i);
    }

    // 落点：一团亮火炸开，几缕余火往上窜。
    private static void FireBurst(Node2D holder, Vector2 at)
    {
        var flash = new Sprite2D
        {
            Texture = KakarotFxKit.SoftDot,
            Material = KakarotFxKit.Additive(),
            Modulate = new Color(1f, 0.6f, 0.25f, 0.55f),
            Position = at,
            Scale = Vector2.One * 0.5f,
        };
        holder.AddChild(flash);
        var ft = flash.CreateTween().SetParallel(true);
        ft.TweenProperty(flash, "scale", Vector2.One * 1.7f, 0.26f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        ft.TweenProperty(flash, "modulate:a", 0f, 0.3f);

        for (var i = 0; i < 12; i++)
        {
            var ember = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = KakarotFxKit.Additive(),
                Modulate = new Color(FireRamp[1 + i % 3], 0.9f),
                Position = at + new Vector2((GD.Randf() * 2f - 1f) * 60f, (GD.Randf() * 2f - 1f) * 50f),
                Scale = Vector2.One * Mathf.Lerp(0.16f, 0.34f, GD.Randf()),
            };
            holder.AddChild(ember);
            var life = Mathf.Lerp(0.45f, 0.9f, GD.Randf());
            var tw = ember.CreateTween().SetParallel(true);
            tw.TweenProperty(ember, "position", ember.Position + new Vector2((GD.Randf() * 2f - 1f) * 30f, -Mathf.Lerp(70f, 160f, GD.Randf())), life)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(ember, "scale", ember.Scale * 0.3f, life);
            tw.TweenProperty(ember, "modulate:a", 0f, life);
        }
    }

    // 斩痕：一道月牙形的气刃斜劈过目标，头粗尾细，一闪就收。
    public static void Crescent(Node2D layer, Vector2 center, float radius, bool leftToRight, float tiltDegrees, Color? tint = null)
    {
        var line = new Line2D
        {
            Width = radius * 0.22f,
            WidthCurve = new Curve(),
            DefaultColor = new Color(0.85f, 0.95f, 1f, 0.95f),
            Material = KakarotFxKit.Additive(),
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
            ZIndex = 33,
        };
        line.WidthCurve.AddPoint(new Vector2(0f, 0.05f));
        line.WidthCurve.AddPoint(new Vector2(0.55f, 1f));
        line.WidthCurve.AddPoint(new Vector2(1f, 0.1f));
        line.Gradient = new Gradient
        {
            Offsets = new[] { 0f, 0.6f, 1f },
            Colors = new[] { new Color(0.5f, 0.8f, 1f, 0f), new Color(0.9f, 0.97f, 1f, 1f), new Color(1f, 1f, 1f, 0.9f) },
        };
        if (tint is Color t)
        {
            line.Modulate = t;
        }
        const int segments = 18;
        var start = Mathf.DegToRad(-60f);
        var end = Mathf.DegToRad(60f);
        var points = new Vector2[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            var a = Mathf.Lerp(start, end, i / (float)segments);
            points[i] = new Vector2(Mathf.Cos(a) * radius * 0.45f, Mathf.Sin(a) * radius);
        }

        line.Points = points;
        layer.AddChild(line);
        line.GlobalPosition = center;
        line.GlobalScale = new Vector2(leftToRight ? 1f : -1f, 1f);
        line.GlobalRotation = Mathf.DegToRad(tiltDegrees);
        var tw = line.CreateTween().SetParallel(true);
        tw.TweenProperty(line, "scale", line.Scale * new Vector2(1.25f, 1.08f), 0.18f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(line, "modulate:a", 0f, 0.2f).SetDelay(0.04f);
        KakarotFxKit.FreeLater(line, 0.3f);
    }

    // 连打：在目标胸口附近错开位置连着炸几个拳点，每个带几道出拳方向的速度线。
    public static void Flurry(Node2D layer, Vector2 center, int punches, float spacing, float facing)
    {
        for (var i = 0; i < punches; i++)
        {
            var at = center + new Vector2((GD.Randf() * 2f - 1f) * 46f, (GD.Randf() * 2f - 1f) * 56f);
            var delay = i * spacing;
            layer.GetTree().CreateTimer(delay).Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(layer))
                {
                    Punch(layer, at, facing, 1.35f);
                }
            };
        }
    }

    // 单个拳点：小白闪 + 一圈薄环 + 三道逆着出拳方向的速度线。
    public static void Punch(Node2D layer, Vector2 at, float facing, float size, Color? tint = null)
    {
        var holder = new Node2D { ZIndex = 33 };
        layer.AddChild(holder);
        holder.GlobalPosition = at;
        holder.GlobalScale = Vector2.One * size;
        if (tint is Color t)
        {
            holder.Modulate = t;
        }

        var flash = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = new Color(1f, 1f, 0.95f, 0.85f), Scale = Vector2.One * 0.3f };
        holder.AddChild(flash);
        var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(1f, 0.95f, 0.8f, 0.7f), Scale = Vector2.One * 0.25f };
        holder.AddChild(ring);
        for (var k = 0; k < 3; k++)
        {
            var y = (k - 1) * 12f + (GD.Randf() - 0.5f) * 6f;
            var len = Mathf.Lerp(40f, 70f, GD.Randf());
            var line = new Line2D
            {
                Width = 2.5f,
                DefaultColor = new Color(1f, 1f, 1f, 0.7f),
                Material = KakarotFxKit.Additive(),
                Points = new[] { new Vector2(-facing * 18f, y), new Vector2(-facing * (18f + len), y) },
            };
            holder.AddChild(line);
        }

        var tw = holder.CreateTween().SetParallel(true);
        tw.TweenProperty(flash, "scale", Vector2.One * 0.75f, 0.1f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(ring, "scale", Vector2.One * 1.1f, 0.14f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(holder, "modulate:a", 0f, 0.14f).SetDelay(0.03f);
        KakarotFxKit.FreeLater(holder, 0.2f);
    }

    // 暴击爆点：大一号的拳点，加十字星芒和一圈集中线。
    public static void Critical(Node2D layer, Vector2 at, float facing)
    {
        Punch(layer, at, facing, 1.7f);
        KakarotAfterimageFx.ImpactLines(layer, at, 170f);

        var star = new Node2D { ZIndex = 34 };
        layer.AddChild(star);
        star.GlobalPosition = at;
        star.GlobalScale = Vector2.One;
        foreach (var angle in new[] { 0f, Mathf.Pi / 2f, Mathf.Pi / 4f, -Mathf.Pi / 4f })
        {
            var longArm = Mathf.IsZeroApprox(angle) || Mathf.IsEqualApprox(angle, Mathf.Pi / 2f);
            var reach = longArm ? 120f : 60f;
            var dir = Vector2.FromAngle(angle);
            var arm = new Line2D
            {
                Width = longArm ? 7f : 4f,
                WidthCurve = new Curve(),
                DefaultColor = new Color(1f, 0.95f, 0.75f, 0.95f),
                Material = KakarotFxKit.Additive(),
                Points = new[] { -dir * reach, Vector2.Zero, dir * reach },
            };
            arm.WidthCurve.AddPoint(new Vector2(0f, 0f));
            arm.WidthCurve.AddPoint(new Vector2(0.5f, 1f));
            arm.WidthCurve.AddPoint(new Vector2(1f, 0f));
            star.AddChild(arm);
        }

        star.Scale = Vector2.One * 0.4f;
        var tw = star.CreateTween().SetParallel(true);
        tw.TweenProperty(star, "scale", Vector2.One * 1.15f, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(star, "rotation", 0.25f, 0.3f);
        tw.TweenProperty(star, "modulate:a", 0f, 0.2f).SetDelay(0.12f);
        KakarotFxKit.FreeLater(star, 0.36f);
    }

    // 帅爆镜子：敌人面前立起一面镜子，映出悟空的脸，闪一下星光；挨拳后裂开，再碎成一地玻璃。
    public static void Mirror(Node2D layer, Vector2 center, float facing, Texture2D face, float crackAt, float shatterAt)
    {
        const float w = 120f, h = 190f;
        var mirror = new Node2D { ZIndex = 31 };
        layer.AddChild(mirror);
        mirror.GlobalPosition = center;
        mirror.GlobalScale = new Vector2(1f, 0.05f);

        var frame = new Polygon2D { Polygon = Oval(w / 2f + 9f, h / 2f + 9f), Color = new Color(0.72f, 0.74f, 0.8f) };
        var glass = new Polygon2D { Polygon = Oval(w / 2f, h / 2f), Color = new Color(0.62f, 0.78f, 0.9f, 0.85f) };
        mirror.AddChild(frame);
        mirror.AddChild(glass);
        if (face != null)
        {
            // 只露出头和肩，镜像左右翻过来。
            var reflection = new Sprite2D
            {
                Texture = face,
                RegionEnabled = true,
                RegionRect = new Rect2(face.GetWidth() * 0.25f, face.GetHeight() * 0.04f, face.GetWidth() * 0.5f, face.GetHeight() * 0.4f),
                FlipH = facing > 0f,
                Modulate = new Color(0.85f, 0.95f, 1f, 0.55f),
            };
            reflection.Scale = Vector2.One * (w * 0.95f / (face.GetWidth() * 0.5f));
            mirror.AddChild(reflection);
        }

        var shine = new Line2D { Width = 10f, DefaultColor = new Color(1f, 1f, 1f, 0.55f), Points = new[] { new Vector2(-w * 0.3f, -h * 0.25f), new Vector2(-w * 0.05f, -h * 0.42f) } };
        mirror.AddChild(shine);

        var tw = mirror.CreateTween();
        tw.TweenProperty(mirror, "global_scale", Vector2.One, 0.1f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        var glintAt = center + new Vector2(w * 0.28f, -h * 0.32f);
        layer.GetTree().CreateTimer(0.1f).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                Glint(layer, glintAt, 46f);
            }
        };

        var cracks = new Node2D();
        mirror.AddChild(cracks);
        layer.GetTree().CreateTimer(crackAt).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(cracks))
            {
                return;
            }

            var hit = new Vector2(-facing * w * 0.1f, h * 0.05f);
            for (var i = 0; i < 9; i++)
            {
                var a = Mathf.Tau * i / 9f + (GD.Randf() - 0.5f) * 0.4f;
                var mid = hit + Vector2.FromAngle(a) * Mathf.Lerp(18f, 40f, GD.Randf());
                var end = hit + Vector2.FromAngle(a + (GD.Randf() - 0.5f) * 0.3f) * Mathf.Lerp(60f, 110f, GD.Randf());
                cracks.AddChild(new Line2D { Width = 2f, DefaultColor = new Color(1f, 1f, 1f, 0.95f), Points = new[] { hit, mid, end } });
            }
        };

        layer.GetTree().CreateTimer(shatterAt).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(mirror))
            {
                return;
            }

            var origin = mirror.GlobalPosition;
            mirror.QueueFree();
            for (var i = 0; i < 18; i++)
            {
                var size = Mathf.Lerp(10f, 26f, GD.Randf());
                var shard = new Polygon2D
                {
                    Polygon = new[] { new Vector2(0f, -size), new Vector2(size * 0.7f, size * 0.6f), new Vector2(-size * 0.6f, size * 0.4f) },
                    Color = i % 3 == 0 ? new Color(0.95f, 0.98f, 1f, 0.95f) : new Color(0.62f, 0.78f, 0.92f, 0.9f),
                    ZIndex = 32,
                };
                layer.AddChild(shard);
                shard.GlobalPosition = origin + new Vector2((GD.Randf() - 0.5f) * w, (GD.Randf() - 0.5f) * h);
                shard.GlobalScale = Vector2.One;
                // 往远离悟空的一侧飞，带一点下坠。
                var fly = new Vector2(facing * Mathf.Lerp(60f, 220f, GD.Randf()), Mathf.Lerp(-120f, 40f, GD.Randf()));
                var life = Mathf.Lerp(0.4f, 0.7f, GD.Randf());
                var st = shard.CreateTween().SetParallel(true);
                st.TweenProperty(shard, "global_position", shard.GlobalPosition + fly, life).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                st.TweenProperty(shard, "rotation", (GD.Randf() - 0.5f) * 9f, life);
                st.TweenProperty(shard, "modulate:a", 0f, life * 0.5f).SetDelay(life * 0.5f);
                KakarotFxKit.FreeLater(shard, life + 0.05f);
            }

            Glint(layer, origin + new Vector2(facing * 30f, -40f), 70f);
        };
    }

    private static Vector2[] Oval(float rx, float ry)
    {
        var points = new Vector2[24];
        for (var i = 0; i < points.Length; i++)
        {
            var a = Mathf.Tau * i / points.Length;
            points[i] = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }

        return points;
    }

    // 一颗四角星光，「帅」的那一闪。
    public static void Glint(Node2D layer, Vector2 at, float reach)
    {
        var star = new Node2D { ZIndex = 34 };
        layer.AddChild(star);
        star.GlobalPosition = at;
        star.GlobalScale = Vector2.One;
        foreach (var angle in new[] { 0f, Mathf.Pi / 2f })
        {
            var dir = Vector2.FromAngle(angle);
            var arm = new Line2D
            {
                Width = 6f,
                WidthCurve = new Curve(),
                DefaultColor = new Color(1f, 1f, 0.92f, 1f),
                Material = KakarotFxKit.Additive(),
                Points = new[] { -dir * reach, Vector2.Zero, dir * reach },
            };
            arm.WidthCurve.AddPoint(new Vector2(0f, 0f));
            arm.WidthCurve.AddPoint(new Vector2(0.5f, 1f));
            arm.WidthCurve.AddPoint(new Vector2(1f, 0f));
            star.AddChild(arm);
        }

        star.Scale = Vector2.One * 0.2f;
        var tw = star.CreateTween();
        tw.TweenProperty(star, "scale", Vector2.One, 0.08f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.Parallel().TweenProperty(star, "rotation", 0.4f, 0.24f);
        tw.TweenProperty(star, "scale", Vector2.Zero, 0.14f);
        KakarotFxKit.FreeLater(star, 0.3f);
    }
}
