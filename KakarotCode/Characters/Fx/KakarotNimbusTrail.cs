using System.Collections.Generic;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 卡牌飞向牌堆时的筋斗云：身后一道黄色云带，沿路丢下一朵朵小云慢慢散开。
// 挂在 NCardTrailVfx 底下，它每帧把自己挪到卡牌位置；云和云带放在 TopLevel 节点里，留在世界坐标原地。
public sealed partial class KakarotNimbusTrail : Node2D
{
    public const string PuffPath = "res://Kakarot/Images/Vfx/kakarot_nimbus_puff.png";

    private const float PuffSpacing = 20f;
    private const float Teleport = 300f;
    private const float PuffLife = 0.37f;
    private const int StreakPoints = 11;
    private const float PuffAlpha = 0.72f;

    private static readonly Gradient StreakFade = new()
    {
        Offsets = new[] { 0f, 1f },
        Colors = new[] { new Color(1f, 0.82f, 0.24f, 0f), new Color(1f, 0.82f, 0.24f, 0.6f) },
    };

    private static readonly Gradient CoreFade = new()
    {
        Offsets = new[] { 0f, 1f },
        Colors = new[] { new Color(1f, 0.96f, 0.7f, 0f), new Color(1f, 0.96f, 0.7f, 0.55f) },
    };

    private static readonly Curve Taper = MakeTaper();

    private Node2D _world;
    private Line2D _streak;
    private Line2D _core;
    private Texture2D _puff;
    private Vector2 _last;
    private bool _started;
    private float _scale = 1f;
    private readonly Queue<Vector2> _points = new();
    private readonly RandomNumberGenerator _rng = new();

    public static KakarotNimbusTrail Attach(Node2D trailRoot, float scale = 1f, Texture2D puff = null)
    {
        var trail = new KakarotNimbusTrail { Name = "KakarotNimbusTrail", _scale = scale, _puff = puff };
        trailRoot.AddChild(trail);
        return trail;
    }

    public override void _Ready()
    {
        _puff ??= ResourceLoader.Load<Texture2D>(PuffPath);
        _world = new Node2D { TopLevel = true, ShowBehindParent = true };
        AddChild(_world);
        _streak = NewLine(44f * _scale, StreakFade);
        _core = NewLine(16f * _scale, CoreFade);
    }

    private Line2D NewLine(float width, Gradient gradient)
    {
        var line = new Line2D
        {
            Width = width,
            WidthCurve = Taper,
            Gradient = gradient,
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
            Antialiased = true,
        };
        _world.AddChild(line);
        return line;
    }

    public override void _Process(double delta)
    {
        var here = GlobalPosition;
        if (!_started)
        {
            _started = true;
            _last = here;
            return;
        }

        var step = here - _last;
        var length = step.Length();
        // 卡牌刚生成那一帧位置还没跟上，一下跳很远就当重新起步，不拉一条横穿屏幕的线。
        if (length > Teleport)
        {
            _last = here;
            _points.Clear();
            return;
        }

        if (length >= 1f)
        {
            var spacing = PuffSpacing * _scale;
            for (var travelled = spacing; travelled <= length; travelled += spacing)
            {
                SpawnPuff(_last + step * (travelled / length), step / length);
            }

            if (length >= spacing)
            {
                _last = here;
            }
        }

        _points.Enqueue(here);
        while (_points.Count > StreakPoints)
        {
            _points.Dequeue();
        }

        var pts = _points.ToArray();
        _streak.Points = pts;
        _core.Points = pts;
    }

    private void SpawnPuff(Vector2 at, Vector2 dir)
    {
        if (_puff == null)
        {
            return;
        }

        var side = new Vector2(-dir.Y, dir.X) * _rng.RandfRange(-12f, 12f) * _scale;
        var size = _rng.RandfRange(0.5f, 0.72f) * _scale;
        var puff = new Sprite2D
        {
            Texture = _puff,
            Position = at + side,
            Scale = Vector2.One * size * 0.6f,
            Rotation = _rng.RandfRange(-0.25f, 0.25f),
            FlipH = _rng.Randf() < 0.5f,
            Modulate = new Color(1f, 1f, 1f, PuffAlpha),
        };
        _world.AddChild(puff);
        // 新云插到云带底下，云带压在最上面读起来才是一道连着的云。
        _world.MoveChild(puff, 0);

        var drift = -dir * _rng.RandfRange(10f, 22f) * _scale + new Vector2(0f, _rng.RandfRange(2f, 8f));
        var tw = puff.CreateTween().SetParallel(true);
        tw.TweenProperty(puff, "scale", Vector2.One * size, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(puff, "position", puff.Position + drift, PuffLife).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(puff, "modulate:a", 0f, PuffLife * 0.6f).SetDelay(PuffLife * 0.4f);
        tw.TweenProperty(puff, "scale", Vector2.One * size * 0.7f, PuffLife * 0.6f).SetDelay(PuffLife * 0.4f);
        KakarotFxKit.FreeLater(puff, PuffLife + 0.05f);
    }

    private static Curve MakeTaper()
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0f, 0.1f));
        curve.AddPoint(new Vector2(0.75f, 0.85f));
        curve.AddPoint(new Vector2(1f, 1f));
        return curve;
    }
}
