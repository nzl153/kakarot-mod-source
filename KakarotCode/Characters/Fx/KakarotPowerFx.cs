using System;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

namespace KakarotMod.KakarotCode.Characters.Fx;

public enum KakarotPowerFxKind
{
    Nimbus,
    AngerMark,
    Awakening,
}

// 能力牌的常驻小特效：挂在立绘旁边，跟着人走；能力没了就自己淡出删掉。
// 常驻的东西要安静：幅度小、不闪、不抢战斗画面。
public sealed partial class KakarotPowerFx : Node2D
{
    private const float PollSeconds = 0.3f;

    private Sprite2D _model;
    private Func<bool> _active;
    private Func<Vector2> _head;
    private KakarotPowerFxKind _kind;
    private Node2D _body;
    private Line2D _tail;
    private readonly System.Collections.Generic.List<Vector2> _trail = new();
    private float _time;
    private float _poll;
    private bool _leaving;
    private bool _combatSeen;
    private bool _placed;

    // 同一种特效只挂一份；已经有了就什么都不做。head 只有怒筋要用（头顶的世界坐标）。
    public static void Ensure(Node2D layer, Sprite2D model, KakarotPowerFxKind kind, Func<bool> active, Func<Vector2> head = null)
    {
        var name = "KakarotPowerFx_" + kind;
        if (layer.GetNodeOrNull(name) is KakarotPowerFx existing && !existing._leaving)
        {
            return;
        }

        var fx = new KakarotPowerFx { Name = name, _model = model, _active = active, _head = head, _kind = kind };
        layer.AddChild(fx);
        // 云停在身后，要画在人后面；用负 z 会被战斗背景盖住，所以同层排到立绘前面。
        if (kind == KakarotPowerFxKind.Nimbus && model.GetParent() == layer)
        {
            fx.ZIndex = model.ZIndex;
            layer.MoveChild(fx, model.GetIndex());
        }
    }

    public override void _Ready()
    {
        _body = new Node2D();
        AddChild(_body);
        switch (_kind)
        {
            case KakarotPowerFxKind.Nimbus:
                BuildNimbus();
                break;
            case KakarotPowerFxKind.AngerMark:
                BuildAngerMark();
                break;
            case KakarotPowerFxKind.Awakening:
                BuildAwakening();
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!GodotObject.IsInstanceValid(_model))
        {
            QueueFree();
            return;
        }

        var dt = (float)delta;
        _time += dt;
        _poll -= dt;
        // 战斗结束、奖励 / 选牌界面盖上来就走，别挂在界面上面。
        var inCombat = CombatManager.Instance.IsInProgress;
        _combatSeen |= inCombat;
        if (!_leaving && _combatSeen && !inCombat && NOverlayStack.Instance?.Peek() != null)
        {
            Leave(0.15f);
        }
        else if (!_leaving && _poll <= 0f)
        {
            _poll = PollSeconds;
            if (!_active())
            {
                Leave();
            }
        }

        switch (_kind)
        {
            case KakarotPowerFxKind.Nimbus:
                FollowNimbus(dt);
                break;
            case KakarotPowerFxKind.AngerMark:
                FollowAngerMark();
                break;
            case KakarotPowerFxKind.Awakening:
                GlobalPosition = _model.ToGlobal(_model.GetRect().GetCenter());
                break;
        }
    }

    private void Leave(float seconds = 0.35f)
    {
        _leaving = true;
        // 让出名字，淡出途中能力又上来时可以马上挂一份新的。
        Name = Name + "_Leaving";
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 0f, seconds);
        tw.TweenCallback(Callable.From(QueueFree));
    }

    private Vector2 BodySize() => _model.GetRect().Size * _model.GlobalScale.Abs();

    private float Facing() => _model.FlipH ? -1f : 1f;

    // 筋斗云：手绘卡通的小黄云，带一条拖尾，在身后慢慢来回游；人不动，云自己动。
    private void BuildNimbus()
    {
        GlobalScale = Vector2.One;
        var k = BodySize().Y / 360f;
        var outline = new Color(0.62f, 0.38f, 0.06f);
        var fill = new Color(1f, 0.8f, 0.22f);
        var light = new Color(1f, 0.95f, 0.62f);
        (float X, float Y, float R)[] blobs =
        {
            (-30f, 5f, 14f), (-14f, -4f, 18f), (6f, -8f, 20f), (26f, -1f, 15f), (40f, 6f, 10f), (-4f, 7f, 17f), (18f, 9f, 13f),
        };

        _tail = new Line2D
        {
            Width = 22f * k,
            WidthCurve = new Curve(),
            Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { fill, fill with { A = 0f } } },
            BeginCapMode = Line2D.LineCapMode.Round,
        };
        _tail.WidthCurve.AddPoint(new Vector2(0f, 1f));
        _tail.WidthCurve.AddPoint(new Vector2(1f, 0.1f));
        AddChild(_tail);
        MoveChild(_tail, 0);

        foreach (var (x, y, r) in blobs)
        {
            _body.AddChild(new Polygon2D { Polygon = Disc((r + 3f) * k), Color = outline, Position = new Vector2(x, y) * k });
        }

        foreach (var (x, y, r) in blobs)
        {
            _body.AddChild(new Polygon2D { Polygon = Disc(r * k), Color = fill, Position = new Vector2(x, y) * k });
        }

        // 高光压扁成一条条连着的亮边，不要一颗颗圆点。
        foreach (var (x, y, r) in blobs)
        {
            if (y < 0f)
            {
                _body.AddChild(new Polygon2D { Polygon = Disc(r * 0.7f * k, 0.45f), Color = light, Position = new Vector2(x - r * 0.1f, y - r * 0.4f) * k });
            }
        }

        Modulate = new Color(1f, 1f, 1f, 0f);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.3f);
    }

    private static Vector2[] Disc(float radius, float squash = 1f)
    {
        var pts = new Vector2[20];
        for (var i = 0; i < pts.Length; i++)
        {
            var a = i * Mathf.Tau / pts.Length;
            pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * squash) * radius;
        }

        return pts;
    }

    // 停在脚边身后，贴着地皮小幅来回游、轻轻浮；两个频率错开，看着不机械。
    private Vector2 NimbusSpot()
    {
        var size = BodySize();
        var center = _model.ToGlobal(_model.GetRect().GetCenter());
        var sway = Mathf.Sin(_time * 0.8f) * 0.08f + Mathf.Sin(_time * 1.9f) * 0.02f;
        var feetY = size.Y * 0.47f;
        return center + new Vector2(-Facing() * size.X * (0.34f + sway), feetY - size.Y * (0.05f + Mathf.Sin(_time * 1.3f) * 0.015f));
    }

    private void FollowNimbus(float dt)
    {
        var spot = NimbusSpot();
        if (!_placed)
        {
            GlobalPosition = spot + new Vector2(0f, -BodySize().Y * 0.6f);
            _placed = true;
        }

        GlobalPosition = GlobalPosition.Lerp(spot, 1f - Mathf.Exp(-dt * 5f));
        _body.Rotation = Mathf.Sin(_time * 1.3f) * 0.05f;

        // 拖尾：记下最近的位置，越旧越细越淡；云停着时尾巴收短。
        _trail.Insert(0, GlobalPosition + new Vector2(0f, 4f));
        if (_trail.Count > 14)
        {
            _trail.RemoveAt(_trail.Count - 1);
        }

        var pts = new Vector2[_trail.Count];
        for (var i = 0; i < pts.Length; i++)
        {
            pts[i] = _trail[i] - GlobalPosition;
        }

        _tail.Points = pts;
    }

    // 怒筋：漫画里的「💢」，四段弧在头顶侧边，像血管一样一跳一跳。
    private void BuildAngerMark()
    {
        var red = new Color(0.92f, 0.12f, 0.12f);
        var dark = new Color(0.25f, 0.02f, 0.02f);
        for (var q = 0; q < 4; q++)
        {
            var corner = Vector2.FromAngle(Mathf.Pi / 4f + q * Mathf.Pi / 2f) * 19f;
            var start = Mathf.Pi / 4f + q * Mathf.Pi / 2f + Mathf.Pi * 0.75f;
            var pts = new Vector2[9];
            for (var i = 0; i < pts.Length; i++)
            {
                pts[i] = corner + Vector2.FromAngle(start + i * (Mathf.Pi / 2f) / (pts.Length - 1)) * 13f;
            }

            _body.AddChild(new Line2D { Points = pts, Width = 11f, DefaultColor = dark, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round });
            _body.AddChild(new Line2D { Points = pts, Width = 6f, DefaultColor = red, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round });
        }

        _body.Scale = Vector2.Zero;
        CreateTween().TweenProperty(_body, "scale", Vector2.One, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        ZIndex = 40;
    }

    private void FollowAngerMark()
    {
        var size = BodySize();
        var head = _head?.Invoke() ?? _model.ToGlobal(_model.GetRect().GetCenter()) + new Vector2(0f, -size.Y * 0.36f);
        GlobalPosition = head + new Vector2(Facing() * size.X * 0.2f, -size.Y * 0.09f);
        if (_time > 0.25f)
        {
            // 一下快一下慢的跳，像心跳。
            var beat = Mathf.PosMod(_time, 0.9f);
            var pulse = beat < 0.12f ? Mathf.Sin(beat / 0.12f * Mathf.Pi) : 0f;
            _body.Scale = Vector2.One * (1f + 0.18f * pulse);
        }
    }

    // 赛亚觉醒：身上零星往上飘金色火星，不加气焰，免得和变身气场打架。
    private void BuildAwakening()
    {
        var size = BodySize();
        var embers = new CpuParticles2D
        {
            Amount = 16,
            Lifetime = 1.4f,
            Texture = KakarotFxKit.SoftDot,
            Material = KakarotFxKit.Additive(),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(size.X * 0.32f, size.Y * 0.36f),
            Direction = Vector2.Up,
            Spread = 12f,
            Gravity = Vector2.Zero,
            InitialVelocityMin = 30f,
            InitialVelocityMax = 60f,
            ScaleAmountMin = 0.08f,
            ScaleAmountMax = 0.15f,
            ColorRamp = new Gradient
            {
                Offsets = new[] { 0f, 0.2f, 1f },
                Colors = new[] { new Color(1f, 0.85f, 0.35f, 0f), new Color(1f, 0.86f, 0.4f, 0.9f), new Color(1f, 0.6f, 0.15f, 0f) },
            },
            LocalCoords = false,
        };
        _body.AddChild(embers);
        ZIndex = 30;
    }
}
