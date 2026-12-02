using Godot;
using KakarotMod.KakarotCode.Characters.Fx;

namespace KakarotMod.KakarotCode.Monsters.Frieza.Fx;

// 基纽特战队新机制的演出：古尔多时停、利库姆护盾与破盾、基纽换身、吉斯巴特接应、第一波撤退、挨打后仰。只依赖 Godot。
public static class FriezaSquadFx
{
    public const string GuardNodeName = "FriezaRecoomeGuard";

    private static readonly Color TimeGreen = new(0.35f, 1f, 0.7f);

    // 古尔多时停：自己身上一圈绿波纹往外推，目标身上落下一个表盘，指针转半圈后定住。
    public static void TimeStop(Node2D layer, Vector2 caster, Vector2[] targets, float bodyHeight)
    {
        for (var i = 0; i < 3; i++)
        {
            SpawnRing(layer, caster, TimeGreen, 0.2f, 1.6f + i * 0.4f, 0.45f, i * 0.08f);
        }

        foreach (var at in targets)
        {
            var dial = new Node2D { ZIndex = 42 };
            layer.AddChild(dial);
            dial.GlobalPosition = at;
            var radius = bodyHeight * 0.32f;
            var face = new Line2D { Width = 4f, DefaultColor = new Color(TimeGreen, 0.85f), Material = KakarotFxKit.Additive(), Closed = true };
            for (var k = 0; k < 48; k++)
            {
                face.AddPoint(Vector2.FromAngle(k * Mathf.Tau / 48f) * radius);
            }

            dial.AddChild(face);
            for (var k = 0; k < 12; k++)
            {
                var dir = Vector2.FromAngle(k * Mathf.Tau / 12f);
                var tick = new Line2D { Width = k % 3 == 0 ? 5f : 3f, DefaultColor = new Color(TimeGreen, 0.8f), Material = KakarotFxKit.Additive() };
                tick.AddPoint(dir * radius * 0.82f);
                tick.AddPoint(dir * radius * 0.95f);
                dial.AddChild(tick);
            }

            var hand = new Line2D { Width = 5f, DefaultColor = new Color(0.85f, 1f, 0.92f, 0.95f), Material = KakarotFxKit.Additive() };
            hand.AddPoint(Vector2.Zero);
            hand.AddPoint(new Vector2(0f, -radius * 0.75f));
            dial.AddChild(hand);

            dial.Scale = Vector2.One * 1.6f;
            dial.Modulate = new Color(1f, 1f, 1f, 0f);
            var tw = dial.CreateTween();
            tw.TweenProperty(dial, "modulate:a", 1f, 0.12f);
            tw.Parallel().TweenProperty(dial, "scale", Vector2.One, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(hand, "rotation", Mathf.Pi * 1.5f, 0.35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            // 定住那一下闪白，再整盘淡出。
            tw.TweenProperty(dial, "modulate", new Color(1.8f, 1.8f, 1.8f, 1f), 0.04f);
            tw.TweenProperty(dial, "modulate", new Color(1f, 1f, 1f, 1f), 0.1f);
            tw.TweenInterval(0.25f);
            tw.TweenProperty(dial, "modulate:a", 0f, 0.25f);
            KakarotFxKit.FreeLater(dial, 1.3f);
        }
    }

    // 利库姆蓄力：身上一层橙色护盾，挂在立绘上，直到重击出手或被打破。
    public static void ChargeGuard(Sprite2D model, float bodyHeight)
    {
        ClearGuard(model);
        var guard = new Node2D { Name = GuardNodeName, ZIndex = 5 };
        model.GetParent().AddChild(guard);
        guard.Position = model.Position;

        var scale = bodyHeight * 1.2f / KakarotFxKit.Ring.GetHeight();
        var shell = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(1f, 0.6f, 0.25f, 0.95f), Scale = new Vector2(0.75f, 1f) * scale };
        var fill = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = new Color(1f, 0.45f, 0.15f, 0.22f), Scale = new Vector2(0.75f, 1f) * scale * 1.1f };
        guard.AddChild(fill);
        guard.AddChild(shell);

        guard.Scale = Vector2.One * 0.6f;
        var pop = guard.CreateTween();
        pop.TweenProperty(guard, "scale", Vector2.One, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        var pulse = shell.CreateTween().SetLoops();
        pulse.TweenProperty(shell, "modulate:a", 0.6f, 0.5f).SetTrans(Tween.TransitionType.Sine);
        pulse.TweenProperty(shell, "modulate:a", 1f, 0.5f).SetTrans(Tween.TransitionType.Sine);
    }

    public static void ClearGuard(Sprite2D model)
    {
        if (model.GetParent()?.GetNodeOrNull<Node2D>(GuardNodeName) is { } old)
        {
            old.Name = GuardNodeName + "Old";
            var tw = old.CreateTween();
            tw.TweenProperty(old, "modulate:a", 0f, 0.15f);
            KakarotFxKit.FreeLater(old, 0.2f);
        }
    }

    // 破盾：护盾碎成一圈碎片往外飞，人往后一仰。
    public static void GuardBreak(Node2D layer, Sprite2D model, float bodyHeight)
    {
        var center = model.GlobalPosition;
        if (model.GetParent()?.GetNodeOrNull<Node2D>(GuardNodeName) is { } guard)
        {
            guard.QueueFree();
        }

        SpawnRing(layer, center, new Color(1f, 0.6f, 0.25f), 0.3f, 1.4f, 0.3f, 0f);
        var rng = new RandomNumberGenerator { Seed = (ulong)model.GetInstanceId() };
        for (var i = 0; i < 14; i++)
        {
            var angle = i * Mathf.Tau / 14f + rng.RandfRange(-0.2f, 0.2f);
            var dir = Vector2.FromAngle(angle);
            var start = center + dir * new Vector2(0.4f, 0.55f) * bodyHeight;
            var shard = new Polygon2D
            {
                Polygon = new[] { new Vector2(-10, -4), new Vector2(12, 0), new Vector2(-6, 6) },
                Color = new Color(1f, 0.7f, 0.35f, 0.95f),
                Material = KakarotFxKit.Additive(),
                ZIndex = 42,
            };
            layer.AddChild(shard);
            shard.GlobalPosition = start;
            shard.Rotation = angle;
            var tw = shard.CreateTween().SetParallel(true);
            tw.TweenProperty(shard, "global_position", start + dir * rng.RandfRange(80f, 160f) + new Vector2(0f, 60f), 0.5f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(shard, "rotation", angle + rng.RandfRange(-4f, 4f), 0.5f);
            tw.TweenProperty(shard, "modulate:a", 0f, 0.5f).SetEase(Tween.EaseType.In);
            KakarotFxKit.FreeLater(shard, 0.55f);
        }

        Recoil(model, 24f, 0.12f);
    }

    // 基纽换身：两人各升起一道光柱，两颗光球沿弧线交换位置，落下时两人同时闪白。
    public static void BodyChange(Node2D layer, Sprite2D from, Sprite2D to, float bodyHeight)
    {
        var a = from.GlobalPosition;
        var b = to.GlobalPosition;
        var purple = new Color(0.8f, 0.45f, 1f);
        var gold = new Color(1f, 0.85f, 0.35f);
        Pillar(layer, a, bodyHeight, purple);
        Pillar(layer, b, bodyHeight, gold);

        var lift = new Vector2(0f, -bodyHeight * 0.75f);
        Swap(layer, a, b, lift, purple, 0.25f);
        Swap(layer, b, a, lift * 0.6f, gold, 0.25f);

        layer.GetTree().CreateTimer(0.85f).Timeout += () =>
        {
            foreach (var sprite in new[] { from, to })
            {
                if (GodotObject.IsInstanceValid(sprite))
                {
                    Flash(sprite, new Color(2f, 2f, 2f, 1f));
                }
            }
        };
    }

    private static void Pillar(Node2D layer, Vector2 foot, float bodyHeight, Color color)
    {
        var beam = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = new Color(color, 0f), ZIndex = 41 };
        layer.AddChild(beam);
        beam.GlobalPosition = foot + new Vector2(0f, -bodyHeight * 0.2f);
        beam.GlobalScale = new Vector2(0.35f, 0.1f) * bodyHeight / 128f;
        var tw = beam.CreateTween();
        tw.TweenProperty(beam, "modulate:a", 0.75f, 0.15f);
        tw.Parallel().TweenProperty(beam, "global_scale", new Vector2(0.35f, 1.6f) * bodyHeight / 128f, 0.25f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(0.5f);
        tw.TweenProperty(beam, "modulate:a", 0f, 0.3f);
        KakarotFxKit.FreeLater(beam, 1.3f);
    }

    private static void Swap(Node2D layer, Vector2 from, Vector2 to, Vector2 lift, Color color, float delay)
    {
        var orb = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = new Color(color, 0f), ZIndex = 43, Scale = Vector2.One * 0.8f };
        layer.AddChild(orb);
        orb.GlobalPosition = from;
        var core = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = new Color(1f, 1f, 1f, 0.9f), Scale = Vector2.One * 0.35f };
        orb.AddChild(core);
        var mid = (from + to) / 2f + lift;
        var tw = orb.CreateTween();
        tw.TweenInterval(delay);
        tw.TweenProperty(orb, "modulate:a", 1f, 0.08f);
        tw.TweenMethod(Callable.From<float>(t =>
        {
            var p = from.Lerp(mid, t).Lerp(mid.Lerp(to, t), t);
            orb.GlobalPosition = p;
        }), 0f, 1f, 0.5f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(orb, "scale", Vector2.One * 1.4f, 0.1f);
        tw.Parallel().TweenProperty(orb, "modulate:a", 0f, 0.12f);
        KakarotFxKit.FreeLater(orb, delay + 0.8f);

        // 尾巴：沿途撒几颗小光点。
        for (var i = 1; i <= 6; i++)
        {
            var t = i / 7f;
            layer.GetTree().CreateTimer(delay + 0.08f + 0.5f * t).Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(layer))
                {
                    return;
                }

                var mote = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = color, ZIndex = 42, Scale = Vector2.One * 0.12f };
                layer.AddChild(mote);
                mote.GlobalPosition = from.Lerp(mid, t).Lerp(mid.Lerp(to, t), t);
                var m = mote.CreateTween();
                m.TweenProperty(mote, "modulate:a", 0f, 0.3f);
                KakarotFxKit.FreeLater(mote, 0.35f);
            };
        }
    }

    // 吉斯喊巴特：接上了，两人身上红蓝一闪；没接上，冒一小团灰烟。
    public static void ComboSignal(Node2D layer, Sprite2D model, bool landed, float bodyHeight)
    {
        var head = model.GlobalPosition + new Vector2(0f, -bodyHeight * 0.45f);
        if (landed)
        {
            SpawnRing(layer, head, new Color(1f, 0.25f, 0.2f), 0.15f, 0.9f, 0.3f, 0f);
            SpawnRing(layer, head, new Color(0.3f, 0.6f, 1f), 0.15f, 1.2f, 0.35f, 0.08f);
            Flash(model, new Color(1.5f, 1.2f, 1.4f, 1f));
        }
        else
        {
            KakarotFxKit.SpawnGroundDust(layer, layer.ToLocal(head), 5, 60f, new Color(0.7f, 0.7f, 0.72f, 0.35f), 0.6f);
        }
    }

    // 撤退：原地一道剪影往上斜飞出画面。
    public static void Retreat(Node2D layer, Sprite2D model, Color tint)
    {
        var ghost = KakarotFxKit.CopyLook(model);
        layer.AddChild(ghost);
        ghost.GlobalTransform = model.GlobalTransform;
        ghost.ZIndex = 40;
        var trail = KakarotFxKit.CopyLook(model);
        trail.Material = KakarotFxKit.Silhouette(tint, 0.6f);
        layer.AddChild(trail);
        trail.GlobalTransform = model.GlobalTransform;
        trail.ZIndex = 39;

        var away = new Vector2(260f, -900f);
        var tw = ghost.CreateTween();
        tw.TweenProperty(ghost, "global_position", ghost.GlobalPosition + new Vector2(0f, 18f), 0.1f);
        tw.TweenProperty(ghost, "global_position", ghost.GlobalPosition + away, 0.35f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(ghost, "modulate:a", 0f, 0.35f).SetEase(Tween.EaseType.In);
        var tt = trail.CreateTween();
        tt.TweenInterval(0.1f);
        tt.TweenProperty(trail, "global_position", trail.GlobalPosition + away * 0.4f, 0.3f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tt.Parallel().TweenProperty(trail, "scale", trail.Scale * new Vector2(0.6f, 1.4f), 0.3f);
        tt.Parallel().TweenProperty(trail, "modulate:a", 0f, 0.3f);
        KakarotFxKit.FreeLater(ghost, 0.6f);
        KakarotFxKit.FreeLater(trail, 0.6f);
        KakarotFxKit.SpawnGroundDust(layer, layer.ToLocal(model.GlobalPosition + new Vector2(0f, 120f)), 6, 90f, new Color(0.84f, 0.77f, 0.66f, 0.3f), 0.6f);
    }

    // 挨打：往后一仰再回来，带一下白闪。只动立绘，不动根节点，和呼吸、出招互不打架。
    public static void Recoil(Sprite2D model, float push, float seconds)
    {
        const string RestMeta = "frieza_recoil_rest";
        if (!model.HasMeta(RestMeta))
        {
            model.SetMeta(RestMeta, model.Offset);
        }

        var rest = (Vector2)model.GetMeta(RestMeta);
        var dir = model.FlipH ? -1f : 1f;
        var tw = model.CreateTween();
        tw.TweenProperty(model, "offset", rest + new Vector2(push * dir / model.Scale.X, 0f), seconds * 0.35f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(model, "offset", rest, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        Flash(model, new Color(1.7f, 1.7f, 1.7f, 1f));
    }

    private static void Flash(Sprite2D sprite, Color color)
    {
        var tw = sprite.CreateTween();
        tw.TweenProperty(sprite, "self_modulate", color, 0.04f);
        tw.TweenProperty(sprite, "self_modulate", Colors.White, 0.16f);
    }

    private static void SpawnRing(Node2D layer, Vector2 at, Color color, float from, float to, float seconds, float delay)
    {
        var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(color, 0f), ZIndex = 41 };
        layer.AddChild(ring);
        ring.GlobalPosition = at;
        ring.GlobalScale = Vector2.One * from;
        var tw = ring.CreateTween();
        tw.TweenInterval(delay);
        tw.TweenProperty(ring, "modulate:a", 0.9f, 0.03f);
        tw.TweenProperty(ring, "global_scale", Vector2.One * to, seconds).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.Parallel().TweenProperty(ring, "modulate:a", 0f, seconds);
        KakarotFxKit.FreeLater(ring, delay + seconds + 0.05f);
    }
}
