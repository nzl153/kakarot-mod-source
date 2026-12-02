using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 得气：几粒气从外面收进气弹，收齐时亮一下、往外荡开一圈。替掉原版那颗十字闪星。
// 坐标按气计数器本地 128×128 算，气弹半径约 53。
public sealed partial class KakarotKiGainFx : Node2D
{
    private static readonly Color Mote = new(0.72f, 0.95f, 1f);
    private static readonly Color Flash = new(0.75f, 0.94f, 1f);
    private static readonly Color Wave = new(0.42f, 0.82f, 1f);

    private const float Gather = 0.2f;

    public static void Play(Control counter)
    {
        var fx = new KakarotKiGainFx { Position = counter.Size * 0.5f };
        counter.AddChild(fx);
        counter.MoveChild(fx, 0);
        fx.Build();
    }

    private void Build()
    {
        var rng = new RandomNumberGenerator();
        for (var i = 0; i < 7; i++)
        {
            var angle = i * Mathf.Tau / 7f + rng.RandfRange(-0.3f, 0.3f);
            var from = Vector2.FromAngle(angle) * rng.RandfRange(110f, 135f);
            var mote = Dot(Mote, 0f, 0.14f);
            mote.Position = from;
            mote.Rotation = angle + Mathf.Pi / 2f;
            mote.Scale = new Vector2(0.1f, 0.24f);
            var delay = rng.RandfRange(0f, 0.06f);
            var tw = mote.CreateTween().SetParallel(true);
            tw.TweenProperty(mote, "position", Vector2.FromAngle(angle) * 50f, Gather).SetDelay(delay).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenProperty(mote, "modulate:a", 1f, 0.08f).SetDelay(delay);
            tw.TweenProperty(mote, "modulate:a", 0f, 0.06f).SetDelay(delay + Gather);
        }

        var flash = Dot(Flash, 0f, 0.7f);
        var ft = flash.CreateTween().SetParallel(true);
        ft.TweenProperty(flash, "modulate:a", 0.95f, 0.04f).SetDelay(Gather);
        ft.TweenProperty(flash, "scale", Vector2.One * 1.9f, 0.35f).SetDelay(Gather).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        ft.TweenProperty(flash, "modulate:a", 0f, 0.3f).SetDelay(Gather + 0.06f);

        var ring = new Sprite2D { Texture = KakarotFxKit.Ring, Material = KakarotFxKit.Additive(), Modulate = new Color(Wave, 0f), Scale = Vector2.One * 0.9f };
        AddChild(ring);
        var rt = ring.CreateTween().SetParallel(true);
        rt.TweenProperty(ring, "modulate:a", 0.9f, 0.04f).SetDelay(Gather);
        rt.TweenProperty(ring, "scale", Vector2.One * 1.95f, 0.42f).SetDelay(Gather).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        rt.TweenProperty(ring, "modulate:a", 0f, 0.36f).SetDelay(Gather + 0.06f);

        KakarotFxKit.FreeLater(this, Gather + 0.5f);
    }

    private Sprite2D Dot(Color color, float alpha, float scale)
    {
        var dot = new Sprite2D { Texture = KakarotFxKit.SoftDot, Material = KakarotFxKit.Additive(), Modulate = new Color(color, alpha), Scale = Vector2.One * scale };
        AddChild(dot);
        return dot;
    }
}
