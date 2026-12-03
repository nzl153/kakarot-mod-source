using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 技能牌的小演出。layer 是立绘的父节点；立绘面朝右时 FlipH 为 false。
public static class KakarotSkillCardFx
{
    private static readonly Color RageGold = new(1f, 0.82f, 0.28f);
    private static readonly Color Psychic = new(0.78f, 0.68f, 1f);

    private static Vector2 BodySize(Sprite2D model) => model.GetRect().Size * model.GlobalScale.Abs();
    private static Vector2 BodyCenter(Sprite2D model) => model.ToGlobal(model.GetRect().GetCenter());
    private static float Facing(Sprite2D model) => model.FlipH ? -1f : 1f;

    // 悟空步：左右一晃，原地留下几道残影，脚下扬尘。restLocal 是立绘站定时的本地坐标。
    public static void GokuStep(Node2D layer, Sprite2D model, Vector2 restLocal, Color? tint)
    {
        var size = BodySize(model);
        var feet = BodyCenter(model) + new Vector2(0f, size.Y * 0.47f);
        var back = new Vector2(-Facing(model) * size.Y * 0.16f, 0f);

        KakarotAfterimageFx.LeaveGhost(layer, model, tint);
        var tw = model.CreateTween();
        tw.TweenProperty(model, "position", restLocal + back, 0.07f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => KakarotAfterimageFx.LeaveGhost(layer, model, tint)));
        tw.TweenProperty(model, "position", restLocal - back * 0.55f, 0.09f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => KakarotAfterimageFx.LeaveGhost(layer, model, tint)));
        tw.TweenProperty(model, "position", restLocal, 0.14f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);

        var holder = Holder(layer, feet, 25, 0.8f);
        KakarotFxKit.SpawnGroundDust(holder, Vector2.Zero, 8, size.X * 0.55f, new Color(0.82f, 0.78f, 0.7f, 0.45f), 0.45f);
        var lineColor = Colors.White.Lerp(tint ?? KakarotAfterimageFx.GhostTint, 0.3f) with { A = 0.8f };
        for (var i = 0; i < 7; i++)
        {
            var y = -size.Y * Mathf.Lerp(0.15f, 0.85f, GD.Randf());
            var len = size.X * Mathf.Lerp(0.4f, 0.8f, GD.Randf());
            Streak(holder, new Vector2(-back.X * 0.3f, y), back.Normalized() * len, lineColor, Mathf.Lerp(1.5f, 3f, GD.Randf()), GD.Randf() * 0.1f, 0.18f);
        }
    }

    // 克林之怒：金光在身上闪两下（只闪不变身），身边炸开金色闪电和怒气波，头顶拟声字。
    public static void KrillinRage(Node2D layer, Sprite2D model, string text, Font font)
    {
        var size = BodySize(model);
        var center = BodyCenter(model);
        var holder = Holder(layer, center, 30, 1.3f);

        FlashSilhouette(model, RageGold, new[] { 0.8f, 0.15f, 0.7f, 0f }, new[] { 0.05f, 0.08f, 0.06f, 0.4f });

        var rage = new Color(1f, 0.45f, 0.18f);
        for (var i = 0; i < 2; i++)
        {
            Ring(holder, Vector2.Zero, rage with { A = 0.6f }, size.Y * 0.2f, size.Y * (1.1f + i * 0.4f), 0.5f, i * 0.12f, 0.75f);
        }

        // 闪电贴着身体往外窜，前半秒密集。
        for (var i = 0; i < 12; i++)
        {
            var angle = GD.Randf() * Mathf.Tau;
            var from = new Vector2(Mathf.Cos(angle) * size.X * 0.2f, Mathf.Sin(angle) * size.Y * 0.3f);
            var to = from + Vector2.FromAngle(angle + (GD.Randf() - 0.5f) * 0.6f) * size.Y * Mathf.Lerp(0.3f, 0.55f, GD.Randf());
            Bolt(holder, from, to, RageGold, Mathf.Lerp(2.5f, 4f, GD.Randf()), i * 0.045f, 0.2f);
        }

        for (var i = 0; i < 22; i++)
        {
            var p = new Vector2((GD.Randf() - 0.5f) * size.X * 0.8f, (GD.Randf() - 0.2f) * size.Y * 0.5f);
            var mote = Glow(holder, p, Mathf.Lerp(5f, 11f, GD.Randf()), RageGold with { A = 0f });
            var d = GD.Randf() * 0.4f;
            var mt = mote.CreateTween().SetParallel(true);
            mt.TweenProperty(mote, "modulate:a", 0.9f, 0.08f).SetDelay(d);
            mt.TweenProperty(mote, "position", p + new Vector2(0f, -size.Y * Mathf.Lerp(0.25f, 0.5f, GD.Randf())), 0.7f).SetDelay(d);
            mt.TweenProperty(mote, "modulate:a", 0f, 0.3f).SetDelay(d + 0.4f);
        }

        var feet = center + new Vector2(0f, size.Y * 0.47f);
        var ground = Holder(layer, feet, 25, 1f);
        KakarotFxKit.SpawnGroundRing(ground, Vector2.Zero, rage with { A = 0.7f }, size.X * 1.4f, 0.45f);
        KakarotFxKit.SpawnDebris(ground, Vector2.Zero, 10, size.X * 0.5f, size.Y * 0.35f, 0.7f, 0.15f);

        if (!string.IsNullOrEmpty(text))
        {
            KakarotFxKit.Onomatopoeia(layer, center + new Vector2(size.X * Facing(model) * 0.15f, -size.Y * 0.62f), text, font, new Color(1f, 0.55f, 0.3f));
        }
    }

    // 精神时光屋：身后铺开一片白色空间和地砖，钟针飞转一圈半后停住，人从里面白光一闪。
    public static void TimeChamber(Node2D layer, Sprite2D model)
    {
        var size = BodySize(model);
        var center = BodyCenter(model);
        var feet = center + new Vector2(0f, size.Y * 0.47f);
        // 同层排在立绘前面一个位置，画在人身后；用负 z 会被战斗背景盖住。
        var holder = Holder(layer, center, model.ZIndex, 1.5f);
        if (model.GetParent() == layer)
        {
            layer.MoveChild(holder, model.GetIndex());
        }

        holder.Modulate = new Color(1f, 1f, 1f, 0f);

        Glow(holder, Vector2.Zero, size.Y * 1.25f, new Color(1f, 0.99f, 0.95f, 0.55f));
        Glow(holder, Vector2.Zero, size.Y * 0.7f, new Color(1f, 1f, 1f, 0.5f));

        // 地砖：几条横线越近越宽，加几条往远处收拢的竖线。
        var floor = new Node2D { Position = feet - center };
        holder.AddChild(floor);
        var tileColor = new Color(0.95f, 0.93f, 0.88f, 0.55f);
        for (var i = 0; i < 5; i++)
        {
            var y = -6f + i * i * 4f;
            var half = size.X * (0.9f + i * 0.22f);
            floor.AddChild(new Line2D { Points = new[] { new Vector2(-half, y), new Vector2(half, y) }, Width = 1.5f, DefaultColor = tileColor with { A = tileColor.A * (1f - i * 0.15f) } });
        }

        for (var i = -4; i <= 4; i++)
        {
            floor.AddChild(new Line2D { Points = new[] { new Vector2(i * size.X * 0.2f, -6f), new Vector2(i * size.X * 0.42f, 58f) }, Width = 1.5f, DefaultColor = tileColor with { A = 0.35f } });
        }

        var clock = new Node2D();
        holder.AddChild(clock);
        var radius = size.Y * 0.58f;
        var clockColor = new Color(0.5f, 0.46f, 0.38f, 0.9f);
        clock.AddChild(new Line2D { Points = Circle(radius, 72), Width = 3f, DefaultColor = clockColor, Closed = true });
        for (var i = 0; i < 12; i++)
        {
            var dir = Vector2.FromAngle(i * Mathf.Tau / 12f);
            var inner = i % 3 == 0 ? 0.82f : 0.9f;
            clock.AddChild(new Line2D { Points = new[] { dir * radius * inner, dir * radius * 0.97f }, Width = i % 3 == 0 ? 4f : 2f, DefaultColor = clockColor });
        }

        var hand = new Node2D { Rotation = -Mathf.Pi / 2f };
        clock.AddChild(hand);
        hand.AddChild(new Line2D { Points = new[] { Vector2.Zero, new Vector2(radius * 0.8f, 0f) }, Width = 7f, DefaultColor = clockColor });

        var tw = holder.CreateTween();
        tw.TweenProperty(holder, "modulate:a", 1f, 0.15f);
        tw.Parallel().TweenProperty(hand, "rotation", -Mathf.Pi / 2f + Mathf.Tau * 1.5f, 0.75f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => FlashSilhouette(model, Colors.White, new[] { 0.85f, 0f }, new[] { 0.04f, 0.3f })));
        tw.TweenInterval(0.1f);
        tw.TweenProperty(holder, "modulate:a", 0f, 0.35f);
    }

    // 感应气息：出牌后马上进选牌界面，只在身上亮一下、推一圈淡光。
    public static void SenseKi(Node2D layer, Sprite2D model, Color tint)
    {
        var size = BodySize(model);
        var holder = Holder(layer, BodyCenter(model), 28, 0.8f);
        var color = Colors.White.Lerp(tint, 0.5f);

        FlashSilhouette(model, tint, new[] { 0.35f, 0f }, new[] { 0.12f, 0.45f });
        var glow = Glow(holder, Vector2.Zero, size.Y * 0.55f, color with { A = 0f });
        var gt = glow.CreateTween();
        gt.TweenProperty(glow, "modulate:a", 0.45f, 0.12f);
        gt.TweenProperty(glow, "modulate:a", 0f, 0.45f);
        Ring(holder, Vector2.Zero, color with { A = 0.7f }, size.Y * 0.2f, size.Y * 0.75f, 0.5f, 0.05f, 1f);
    }

    // 念力：同样马上进选牌界面，只在手前聚一团淡紫光，几颗光点被吸过去。
    public static void Telekinesis(Node2D layer, Sprite2D model)
    {
        var size = BodySize(model);
        var hand = BodyCenter(model) + new Vector2(Facing(model) * size.X * 0.42f, -size.Y * 0.1f);
        var holder = Holder(layer, hand, 30, 0.8f);

        Ring(holder, Vector2.Zero, Psychic with { A = 0.8f }, size.Y * 0.3f, 6f, 0.35f, 0f, 1f);
        for (var i = 0; i < 8; i++)
        {
            var from = Vector2.FromAngle(GD.Randf() * Mathf.Tau) * size.Y * Mathf.Lerp(0.2f, 0.35f, GD.Randf());
            var mote = Glow(holder, from, Mathf.Lerp(5f, 9f, GD.Randf()), Psychic);
            var mt = mote.CreateTween();
            mt.TweenProperty(mote, "position", Vector2.Zero, 0.3f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            mt.TweenProperty(mote, "modulate:a", 0f, 0.05f);
        }

        var core = Glow(holder, Vector2.Zero, size.Y * 0.18f, Colors.White.Lerp(Psychic, 0.4f) with { A = 0f });
        var ct = core.CreateTween();
        ct.TweenProperty(core, "modulate:a", 0.9f, 0.2f);
        ct.TweenProperty(core, "modulate:a", 0f, 0.35f);
    }

    // 传气：一团气从胸口划一道弧飞到队友身上，落点炸开一圈；目标就是自己时只在身上亮一下。
    public static void TransmitKi(Node2D layer, Vector2 from, Vector2 to, Color tint)
    {
        var color = Colors.White.Lerp(tint, 0.5f);
        // holder 放在世界原点，子节点直接用世界坐标。
        var holder = Holder(layer, Vector2.Zero, 32, 1.4f);
        float flight = from.DistanceTo(to) < 40f ? 0f : 0.45f;

        if (flight > 0f)
        {
            var orb = new Node2D { Position = from };
            holder.AddChild(orb);
            Glow(orb, Vector2.Zero, 70f, tint with { A = 0.5f });
            Glow(orb, Vector2.Zero, 30f, color);
            var trail = new Line2D { Width = 14f, Material = KakarotFxKit.Additive(), Gradient = new Gradient { Colors = new[] { tint with { A = 0f }, color } } };
            holder.AddChild(trail);
            var peak = (from + to) / 2f + new Vector2(0f, -Mathf.Max(120f, from.DistanceTo(to) * 0.25f));
            var ot = orb.CreateTween();
            ot.TweenMethod(Callable.From<float>(t =>
            {
                var p = from.Lerp(peak, t).Lerp(peak.Lerp(to, t), t);
                orb.Position = p;
                trail.AddPoint(p);
                if (trail.GetPointCount() > 10)
                {
                    trail.RemovePoint(0);
                }
            }), 0f, 1f, flight).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            ot.TweenCallback(Callable.From(() => { orb.Visible = false; trail.Visible = false; }));
        }

        var land = new Node2D { Position = to };
        holder.AddChild(land);
        var lt = land.CreateTween();
        lt.TweenInterval(flight);
        lt.TweenCallback(Callable.From(() =>
        {
            Ring(land, Vector2.Zero, color with { A = 0.8f }, 20f, 150f, 0.4f, 0f, 1f);
            var flash = Glow(land, Vector2.Zero, 90f, color);
            flash.CreateTween().TweenProperty(flash, "modulate:a", 0f, 0.35f);
            for (var i = 0; i < 12; i++)
            {
                var p = new Vector2((GD.Randf() - 0.5f) * 120f, (GD.Randf() - 0.3f) * 80f);
                var mote = Glow(land, p, Mathf.Lerp(4f, 8f, GD.Randf()), color);
                var mt = mote.CreateTween().SetParallel(true);
                mt.TweenProperty(mote, "position", p + new Vector2(0f, -Mathf.Lerp(80f, 160f, GD.Randf())), 0.6f);
                mt.TweenProperty(mote, "modulate:a", 0f, 0.6f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            }
        }));
    }

    // 睡觉：头顶飘出三个 Z，鼻子吹个泡泡后啪地破掉，人往下沉一点再回来。eye 是眼睛的世界坐标。
    public static void Sleep(Node2D layer, Sprite2D model, Vector2 restLocal, Vector2 eye, Font font)
    {
        var size = BodySize(model);
        var face = Facing(model);

        for (var i = 0; i < 3; i++)
        {
            var label = new Label { Text = "Z" };
            if (font != null)
            {
                label.AddThemeFontOverride("font", font);
            }

            label.AddThemeFontSizeOverride("font_size", 34 + i * 12);
            label.AddThemeColorOverride("font_color", new Color(0.86f, 0.93f, 1f));
            label.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.1f, 0.16f));
            label.AddThemeConstantOverride("outline_size", 10);
            var z = Holder(layer, eye + new Vector2(-face * size.X * 0.12f, -size.Y * 0.12f), 40, 2f);
            z.Modulate = new Color(1f, 1f, 1f, 0f);
            z.Rotation = -0.25f;
            z.AddChild(label);
            label.ResetSize();
            label.Position = -label.Size / 2f;
            var zt = z.CreateTween();
            zt.TweenInterval(0.15f + i * 0.3f);
            zt.TweenProperty(z, "modulate:a", 1f, 0.12f);
            zt.Parallel().TweenProperty(z, "position", z.Position + new Vector2(-face * 70f, -110f), 0.9f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            zt.Parallel().TweenProperty(z, "modulate:a", 0f, 0.3f).SetDelay(0.6f);
        }

        var nose = eye + new Vector2(face * size.X * 0.06f, size.Y * 0.03f);
        var bubble = Holder(layer, nose, 41, 1.6f);
        bubble.Scale = Vector2.Zero;
        bubble.AddChild(new Sprite2D { Texture = KakarotFxKit.SoftDot, Modulate = new Color(0.75f, 0.9f, 1f, 0.35f), Scale = Vector2.One * 0.3f });
        bubble.AddChild(new Line2D { Points = Circle(19f, 32), Width = 2.5f, DefaultColor = new Color(0.85f, 0.95f, 1f, 0.9f), Closed = true });
        bubble.AddChild(new Sprite2D { Texture = KakarotFxKit.SoftDot, Modulate = new Color(1f, 1f, 1f, 0.9f), Position = new Vector2(-6f, -7f), Scale = Vector2.One * 0.05f });
        var bt = bubble.CreateTween();
        bt.TweenProperty(bubble, "scale", Vector2.One, 0.7f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        bt.TweenProperty(bubble, "scale", Vector2.One * 0.88f, 0.25f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        bt.TweenProperty(bubble, "scale", Vector2.One * 1.2f, 0.2f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        bt.TweenCallback(Callable.From(() =>
        {
            bubble.Visible = false;
            var pop = Holder(layer, bubble.GlobalPosition, 41, 0.3f);
            Ring(pop, Vector2.Zero, new Color(0.9f, 0.97f, 1f, 0.9f), 18f, 44f, 0.18f, 0f, 1f);
        }));

        var tw = model.CreateTween();
        tw.TweenProperty(model, "position", restLocal + new Vector2(0f, 8f), 0.5f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenInterval(0.6f);
        tw.TweenProperty(model, "position", restLocal, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    // 大胃袋：嘴边喷出饭粒碎屑，身子嚼两下，头顶拟声字。
    public static void BigAppetite(Node2D layer, Sprite2D model, Vector2 eye, string text, Font font)
    {
        var size = BodySize(model);
        var face = Facing(model);
        var mouth = eye + new Vector2(face * size.X * 0.04f, size.Y * 0.045f);
        var holder = Holder(layer, mouth, 35, 1.2f);

        for (var i = 0; i < 16; i++)
        {
            var bit = new Polygon2D
            {
                Polygon = new[] { new Vector2(-6f, -3.5f), new Vector2(6f, -3.5f), new Vector2(4.5f, 3.5f), new Vector2(-4.5f, 3.5f) },
                Color = i % 3 == 0 ? new Color(0.72f, 0.48f, 0.26f) : new Color(1f, 0.98f, 0.92f),
                Rotation = GD.Randf() * Mathf.Tau,
            };
            holder.AddChild(bit);
            var v = new Vector2(face * Mathf.Lerp(80f, 260f, GD.Randf()), -Mathf.Lerp(60f, 220f, GD.Randf()));
            var spin = (GD.Randf() - 0.5f) * 12f;
            var d = i < 8 ? 0f : 0.22f;
            var t0 = bit.Rotation;
            bit.Visible = false;
            var bt = bit.CreateTween();
            bt.TweenInterval(d);
            bt.TweenCallback(Callable.From(() => bit.Visible = true));
            bt.TweenMethod(Callable.From<float>(t =>
            {
                bit.Position = v * t + new Vector2(0f, 700f * t * t);
                bit.Rotation = t0 + spin * t;
            }), 0f, 0.7f, 0.7f);
            bt.Parallel().TweenProperty(bit, "modulate:a", 0f, 0.2f).SetDelay(0.5f);
        }

        // 嚼两口：压扁再拉长，最后回到原始缩放。
        var rest = model.Scale;
        var tw = model.CreateTween();
        for (var i = 0; i < 2; i++)
        {
            tw.TweenProperty(model, "scale", rest * new Vector2(1.05f, 0.95f), 0.07f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(model, "scale", rest * new Vector2(0.98f, 1.03f), 0.08f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }

        tw.TweenProperty(model, "scale", rest, 0.1f);

        if (!string.IsNullOrEmpty(text))
        {
            KakarotFxKit.Onomatopoeia(layer, eye + new Vector2(face * size.X * 0.35f, -size.Y * 0.22f), text, font, new Color(1f, 0.85f, 0.5f));
        }
    }

    // 召唤如意棒：手里冒出一根橙红色的棒子，「唰」地往上伸出画面，停一拍再缩回手里消失。
    public static void RuyiExtend(Node2D layer, Sprite2D model)
    {
        var size = BodySize(model);
        var hand = BodyCenter(model) + new Vector2(Facing(model) * size.X * 0.26f, size.Y * 0.04f);
        var holder = Holder(layer, hand, 32, 1.3f);
        holder.Rotation = Facing(model) * 0.08f;

        var red = new Color(0.88f, 0.3f, 0.12f);
        var glint = new Color(1f, 0.85f, 0.55f);
        var staff = new Line2D { Width = 14f, DefaultColor = red, Points = new[] { new Vector2(0f, 30f), new Vector2(0f, 14f) }, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round };
        var shine = new Line2D { Width = 4f, DefaultColor = new Color(1f, 0.55f, 0.45f), Points = new[] { new Vector2(-3f, 28f), new Vector2(-3f, 14f) } };
        holder.AddChild(staff);
        holder.AddChild(shine);
        holder.Scale = new Vector2(0f, 1f);

        void Length(float len)
        {
            staff.SetPointPosition(1, new Vector2(0f, 14f - len));
            shine.SetPointPosition(1, new Vector2(-3f, 16f - len));
        }

        Length(size.Y * 0.25f);
        var tw = holder.CreateTween();
        tw.TweenProperty(holder, "scale:x", 1f, 0.1f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(0.12f);
        tw.TweenMethod(Callable.From<float>(Length), size.Y * 0.25f, size.Y * 2.6f, 0.14f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(0.22f);
        tw.TweenMethod(Callable.From<float>(Length), size.Y * 2.6f, size.Y * 0.25f, 0.16f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(() => Glow(holder, new Vector2(0f, -size.Y * 0.25f), 40f, glint)));
        tw.TweenProperty(holder, "scale:x", 0f, 0.12f);
        tw.TweenProperty(holder, "modulate:a", 0f, 0.08f);

        // 伸长那一下，棒身两侧拉几道细速度线。
        for (var i = 0; i < 5; i++)
        {
            var x = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(12f, 30f, GD.Randf());
            var y = -size.Y * Mathf.Lerp(0.5f, 1.6f, GD.Randf());
            Streak(holder, new Vector2(x, y), new Vector2(0f, -size.Y * 0.5f), Colors.White with { A = 0.7f }, 2f, 0.22f + GD.Randf() * 0.05f, 0.2f);
        }
    }

    // 琪琪的饭：头顶弹出一碗冒热气的白米饭，晃一下后淡掉。
    public static void QiqiMeal(Node2D layer, Sprite2D model)
    {
        var size = BodySize(model);
        var top = BodyCenter(model) + new Vector2(Facing(model) * size.X * 0.05f, -size.Y * 0.62f);
        var holder = Holder(layer, top, 40, 1.8f);
        holder.Scale = Vector2.Zero;

        var rim = new Color(0.25f, 0.45f, 0.8f);
        var bowl = new Vector2[13];
        for (var i = 0; i < bowl.Length; i++)
        {
            var a = Mathf.Pi * i / (bowl.Length - 1);
            bowl[i] = new Vector2(Mathf.Cos(a) * 32f, Mathf.Sin(a) * 24f);
        }

        holder.AddChild(new Polygon2D { Polygon = Circle(26f, 20, 0.75f), Color = Colors.White, Position = new Vector2(0f, -2f) });
        holder.AddChild(new Line2D { Points = Circle(26f, 20, 0.75f), Width = 2.5f, DefaultColor = new Color(0.55f, 0.52f, 0.45f), Closed = true, Position = new Vector2(0f, -2f) });
        holder.AddChild(new Polygon2D { Polygon = bowl, Color = new Color(0.97f, 0.96f, 0.93f) });
        holder.AddChild(new Line2D { Points = bowl, Width = 3f, DefaultColor = new Color(0.2f, 0.2f, 0.25f) });
        holder.AddChild(new Line2D { Points = new[] { new Vector2(-30f, 6f), new Vector2(30f, 6f) }, Width = 4f, DefaultColor = rim });
        holder.AddChild(new Line2D { Points = new[] { new Vector2(-33f, 0f), new Vector2(33f, 0f) }, Width = 3f, DefaultColor = new Color(0.2f, 0.2f, 0.25f) });

        for (var s = 0; s < 3; s++)
        {
            var steam = new Line2D { Width = 4f, DefaultColor = new Color(1f, 1f, 1f, 0f), BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round };
            holder.AddChild(steam);
            var x0 = (s - 1) * 15f;
            var phase = s * 1.7f;
            var st = steam.CreateTween();
            st.TweenInterval(0.15f + s * 0.12f);
            st.TweenMethod(Callable.From<float>(t =>
            {
                var pts = new Vector2[8];
                for (var i = 0; i < pts.Length; i++)
                {
                    var k = (float)i / (pts.Length - 1);
                    pts[i] = new Vector2(x0 + Mathf.Sin(k * 5f + phase + t * 6f) * 5f, -18f - k * 34f - t * 16f);
                }

                steam.Points = pts;
                steam.DefaultColor = new Color(1f, 1f, 1f, 0.75f * Mathf.Sin(t * Mathf.Pi));
            }), 0f, 1f, 1.1f);
        }

        var tw = holder.CreateTween();
        tw.TweenProperty(holder, "scale", Vector2.One * 1.35f, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(holder, "rotation", 0.08f, 0.15f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(holder, "rotation", -0.06f, 0.2f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(holder, "rotation", 0f, 0.15f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenInterval(0.6f);
        tw.TweenProperty(holder, "modulate:a", 0f, 0.3f);
    }

    // 领悟极意、感悟神境：神系要克制，身上过一层很淡的银光，飘起几颗银点。
    public static void SilverInsight(Node2D layer, Sprite2D model)
    {
        var size = BodySize(model);
        var holder = Holder(layer, BodyCenter(model), 30, 1.4f);
        var silver = new Color(0.85f, 0.9f, 1f);
        FlashSilhouette(model, silver, new[] { 0.22f, 0f }, new[] { 0.25f, 0.7f });
        for (var i = 0; i < 8; i++)
        {
            var p = new Vector2((GD.Randf() - 0.5f) * size.X * 0.6f, (GD.Randf() - 0.3f) * size.Y * 0.5f);
            var mote = Glow(holder, p, Mathf.Lerp(4f, 7f, GD.Randf()), silver with { A = 0f });
            var d = GD.Randf() * 0.3f;
            var mt = mote.CreateTween().SetParallel(true);
            mt.TweenProperty(mote, "modulate:a", 0.8f, 0.2f).SetDelay(d);
            mt.TweenProperty(mote, "position", p + new Vector2(0f, -size.Y * 0.25f), 1f).SetDelay(d);
            mt.TweenProperty(mote, "modulate:a", 0f, 0.4f).SetDelay(d + 0.6f);
        }
    }

    private static Node2D Holder(Node2D layer, Vector2 at, int z, float life)
    {
        var holder = new Node2D { ZIndex = z };
        layer.AddChild(holder);
        holder.GlobalPosition = at;
        holder.GlobalScale = Vector2.One;
        KakarotFxKit.FreeLater(holder, life);
        return holder;
    }

    private static Sprite2D Glow(Node2D parent, Vector2 at, float radius, Color color)
    {
        var glow = new Sprite2D
        {
            Texture = KakarotFxKit.SoftDot,
            Material = KakarotFxKit.Additive(),
            Modulate = color,
            Position = at,
            Scale = Vector2.One * radius / 64f,
        };
        parent.AddChild(glow);
        return glow;
    }

    // 往外扩的细环；squash 把它压成贴地的椭圆。
    private static void Ring(Node2D parent, Vector2 at, Color color, float from, float to, float life, float delay, float squash)
    {
        var line = new Line2D { Position = at, Width = 3f, DefaultColor = color with { A = 0f }, Closed = true, Material = KakarotFxKit.Additive() };
        parent.AddChild(line);
        var tw = line.CreateTween();
        tw.TweenInterval(delay);
        tw.TweenMethod(Callable.From<float>(t =>
        {
            line.Points = Circle(Mathf.Lerp(from, to, t), 64, squash);
            line.Width = Mathf.Lerp(6f, 1.5f, t);
            line.DefaultColor = color with { A = color.A * (1f - t) };
        }), 0f, 1f, life).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private static Vector2[] Circle(float radius, int count, float squash = 1f)
    {
        var pts = new Vector2[count];
        for (var i = 0; i < count; i++)
        {
            var a = i * Mathf.Tau / count;
            pts[i] = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * squash);
        }

        return pts;
    }

    // 一道速度线：从 start 往 dir 方向拉出来再收尾。
    private static void Streak(Node2D parent, Vector2 start, Vector2 dir, Color color, float width, float delay, float life)
    {
        var line = new Line2D { Width = width, DefaultColor = color, Material = KakarotFxKit.Additive(), Points = new[] { start, start }, Visible = false };
        parent.AddChild(line);
        var end = start + dir;
        var tw = line.CreateTween();
        tw.TweenInterval(delay);
        tw.TweenCallback(Callable.From(() => line.Visible = true));
        tw.TweenMethod(Callable.From<float>(t => line.SetPointPosition(1, start.Lerp(end, t))), 0f, 1f, life * 0.45f)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(t => line.SetPointPosition(0, start.Lerp(end, t))), 0f, 1f, life * 0.55f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    // 一道闪电：折线每隔一小段重新抖一次，像在噼啪跳。
    private static void Bolt(Node2D parent, Vector2 from, Vector2 to, Color color, float width, float delay, float life)
    {
        var glow = new Line2D { Width = width * 3.5f, DefaultColor = color with { A = 0.35f }, Material = KakarotFxKit.Additive(), Visible = false };
        var core = new Line2D { Width = width, DefaultColor = Colors.White.Lerp(color, 0.25f), Material = KakarotFxKit.Additive(), Visible = false };
        parent.AddChild(glow);
        parent.AddChild(core);

        void Jag()
        {
            var pts = new Vector2[8];
            var normal = (to - from).Orthogonal().Normalized();
            var amp = from.DistanceTo(to) * 0.14f;
            for (var i = 0; i < pts.Length; i++)
            {
                var t = (float)i / (pts.Length - 1);
                var off = i == 0 || i == pts.Length - 1 ? 0f : (GD.Randf() * 2f - 1f) * amp;
                pts[i] = from.Lerp(to, t) + normal * off;
            }

            glow.Points = pts;
            core.Points = pts;
        }

        var tw = parent.CreateTween();
        tw.TweenInterval(delay);
        tw.TweenCallback(Callable.From(() =>
        {
            Jag();
            glow.Visible = true;
            core.Visible = true;
        }));
        for (var i = 0; i < 3; i++)
        {
            tw.TweenInterval(life / 4f);
            tw.TweenCallback(Callable.From(Jag));
        }

        tw.TweenInterval(life / 4f);
        tw.TweenCallback(Callable.From(() =>
        {
            glow.QueueFree();
            core.QueueFree();
        }));
    }

    // 立绘上叠一层纯色剪影，按给定的关键值依次过渡。
    private static void FlashSilhouette(Sprite2D model, Color color, float[] amounts, float[] seconds)
    {
        var flash = KakarotFxKit.CopyLook(model);
        flash.Material = KakarotFxKit.Silhouette(color, 0f);
        model.AddChild(flash);
        var mat = (ShaderMaterial)flash.Material;
        var tw = flash.CreateTween();
        var last = 0f;
        var total = 0f;
        for (var i = 0; i < amounts.Length; i++)
        {
            var a = last;
            var b = amounts[i];
            tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("amount", v)), a, b, seconds[i]);
            last = b;
            total += seconds[i];
        }

        KakarotFxKit.FreeLater(flash, total + 0.05f);
    }
}
