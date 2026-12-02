using System.Collections.Generic;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 进入大魔路线：脚下亮起魔界法阵，紫光往身上收，成年的样子被压扁缩进一团魔界紫烟，
// 烟里「砰」地弹出小孩悟空。要在换贴图之前调用：它拿当前贴图做缩小的那个人，
// 期间把真身藏起来，结尾再把真身（这时已经换成小孩）放出来。只依赖 Godot，离线预览能直接跑。
public partial class KakarotDaimaShrinkFx : Node2D
{
    private const string NodeName = "KakarotDaimaShrinkFx";
    private const float ShrinkEnd = 0.42f;
    private const float PopEnd = 0.78f;
    private const float Total = 1.25f;

    private static readonly Color Violet = new(0.62f, 0.3f, 0.98f);
    private static readonly Color Pink = new(1f, 0.45f, 0.86f);
    private static readonly Color SmokeLight = new(0.95f, 0.9f, 1f);
    private static readonly Color SmokeShade = new(0.62f, 0.5f, 0.84f);

    private Sprite2D _model;
    private Sprite2D _adult;
    private Sprite2D _adultTint;
    private Sprite2D _kid;
    private Sprite2D _kidFlash;
    private Node2D _glow;
    private Node2D _smoke;
    private Color _modelSelfModulate;
    private Vector2 _feet;
    private float _k = 1f;
    private float _t;
    private bool _popped;
    private readonly List<Bit> _motes = new();
    private readonly List<Bit> _puffs = new();
    private readonly List<Bit> _stars = new();

    private struct Bit
    {
        public Vector2 From;
        public Vector2 Velocity;
        public float Size;
        public float Delay;
        public float Life;
    }

    public static void Play(Sprite2D model)
    {
        if (model?.Texture == null || model.GetParent() is not Node2D parent)
        {
            return;
        }

        parent.GetNodeOrNull<KakarotDaimaShrinkFx>(NodeName)?.Finish();
        var fx = new KakarotDaimaShrinkFx { Name = NodeName, ZIndex = model.ZIndex + 1 };
        parent.AddChild(fx);
        fx.Begin(model);
    }

    private void Begin(Sprite2D model)
    {
        _model = model;
        var h = model.Texture.GetHeight();
        _feet = model.Transform * (model.Offset + new Vector2(0f, h * 0.5f));
        _k = h * Mathf.Abs(model.Scale.Y) / 360f;

        _adult = KakarotFxKit.CopyLook(model);
        _adultTint = KakarotFxKit.CopyLook(model);
        _adultTint.Material = KakarotFxKit.Silhouette(Violet, 1f);
        _adultTint.Modulate = new Color(1f, 1f, 1f, 0f);
        AddChild(_adult);
        AddChild(_adultTint);
        PlaceAt(_adult, Vector2.One);
        PlaceAt(_adultTint, Vector2.One);

        _modelSelfModulate = model.SelfModulate;
        model.SelfModulate = new Color(_modelSelfModulate, 0f);

        // 烟要盖在弹出来的小孩上面，星星和法阵再叠在烟上面。
        _smoke = new Node2D();
        _smoke.Draw += DrawSmoke;
        AddChild(_smoke);
        _glow = new Node2D { Material = KakarotFxKit.Additive() };
        _glow.Draw += DrawGlow;
        AddChild(_glow);

        var chest = Chest;
        for (var i = 0; i < 26; i++)
        {
            var angle = GD.Randf() * Mathf.Tau;
            var dist = (150f + GD.Randf() * 90f) * _k;
            _motes.Add(new Bit
            {
                From = chest + new Vector2(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist * 0.8f),
                Size = (2.5f + GD.Randf() * 2.5f) * _k,
                Delay = GD.Randf() * 0.22f,
                Life = 0.2f + GD.Randf() * 0.08f,
            });
        }
    }

    private Vector2 Chest => _feet - new Vector2(0f, 200f * _k);

    // 让一张贴图的脚底钉在原地，按 squash 缩放。
    private void PlaceAt(Sprite2D sprite, Vector2 squash)
    {
        var h = sprite.Texture.GetHeight();
        sprite.Scale = _model.Scale * squash;
        sprite.Position = _feet - new Vector2(0f, h * 0.5f * Mathf.Abs(sprite.Scale.Y)) - sprite.Offset * sprite.Scale;
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!GodotObject.IsInstanceValid(_model))
        {
            QueueFree();
            return;
        }

        if (!_popped)
        {
            // 先往上一提，再被压扁缩下去，越缩越紫。
            var p = Mathf.Clamp(_t / ShrinkEnd, 0f, 1f);
            var lift = p < 0.25f ? Mathf.Sin(p / 0.25f * Mathf.Pi) * 0.04f : 0f;
            var e = p < 0.25f ? 0f : Mathf.Pow((p - 0.25f) / 0.75f, 2.2f);
            var squash = new Vector2(1f - 0.3f * e + lift * 0.5f, 1f - 0.62f * e + lift);
            PlaceAt(_adult, squash);
            PlaceAt(_adultTint, squash);
            _adultTint.Modulate = new Color(1f, 1f, 1f, 0.7f * Mathf.Pow(p, 1.6f));
            if (_t >= ShrinkEnd)
            {
                Pop();
            }
        }
        else if (_kid != null)
        {
            // 小孩从烟里弹出来：小→略大→回正，身上的白光褪掉。
            var p = Mathf.Clamp((_t - ShrinkEnd) / (PopEnd - ShrinkEnd), 0f, 1f);
            var s = p < 0.45f
                ? Mathf.Lerp(0.55f, 1.1f, Mathf.Sin(p / 0.45f * Mathf.Pi * 0.5f))
                : Mathf.Lerp(1.1f, 1f, Mathf.SmoothStep(0f, 1f, (p - 0.45f) / 0.55f));
            var squash = new Vector2(2f - s, s) * 0.5f + new Vector2(s, s) * 0.5f;
            PlaceAt(_kid, squash);
            PlaceAt(_kidFlash, squash);
            _kidFlash.Modulate = new Color(1f, 1f, 1f, Mathf.Max(0f, 1f - p * 2.2f));
            if (_t >= PopEnd)
            {
                RevealModel();
            }
        }

        _glow.QueueRedraw();
        _smoke.QueueRedraw();
        if (_t >= Total)
        {
            Finish();
        }
    }

    private void Pop()
    {
        _popped = true;
        _adult.QueueFree();
        _adultTint.QueueFree();
        _adult = null;
        _adultTint = null;

        _kid = KakarotFxKit.CopyLook(_model);
        _kidFlash = KakarotFxKit.CopyLook(_model);
        _kidFlash.Material = KakarotFxKit.Silhouette(new Color(1f, 0.92f, 1f), 1f);
        AddChild(_kid);
        AddChild(_kidFlash);
        MoveChild(_kid, _smoke.GetIndex());
        MoveChild(_kidFlash, _smoke.GetIndex());

        var center = _feet - new Vector2(0f, 90f * _k);
        for (var i = 0; i < 20; i++)
        {
            var angle = Mathf.Tau * (i + GD.Randf() * 0.7f) / 20f;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f);
            _puffs.Add(new Bit
            {
                From = center + dir * (30f + GD.Randf() * 50f) * _k,
                Velocity = (dir * (90f + GD.Randf() * 120f) + new Vector2(0f, -30f)) * _k,
                Size = (34f + GD.Randf() * 26f) * _k,
                Life = 0.5f + GD.Randf() * 0.3f,
            });
        }

        for (var i = 0; i < 14; i++)
        {
            var angle = -Mathf.Pi / 2f + (GD.Randf() * 2f - 1f) * 1.4f;
            _stars.Add(new Bit
            {
                From = center,
                Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (220f + GD.Randf() * 200f) * _k,
                Size = (10f + GD.Randf() * 8f) * _k,
                Life = 0.5f + GD.Randf() * 0.25f,
            });
        }
    }

    private void RevealModel()
    {
        if (GodotObject.IsInstanceValid(_model))
        {
            _model.SelfModulate = _modelSelfModulate;
        }

        _kid?.QueueFree();
        _kidFlash?.QueueFree();
        _kid = null;
        _kidFlash = null;
    }

    private void Finish()
    {
        RevealModel();
        QueueFree();
    }

    // 烟走普通混合：先画一层偏紫的阴影，再画亮面，团和团连成一片。
    private void DrawSmoke()
    {
        foreach (var pass in new[] { 0, 1, 2 })
        {
            foreach (var p in _puffs)
            {
                var age = _t - ShrinkEnd;
                var t = age / p.Life;
                if (t >= 1f)
                {
                    continue;
                }

                var grow = 1f - Mathf.Pow(1f - Mathf.Min(1f, t * 2.4f), 3f);
                var r = p.Size * (0.3f + 0.8f * grow) * (1f - 0.45f * t * t);
                var a = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
                var at = p.From + p.Velocity * age * (1f - 0.45f * t);
                if (pass == 0)
                {
                    _smoke.DrawCircle(at + new Vector2(0f, r * 0.15f), r, new Color(SmokeShade, a));
                }
                else if (pass == 1)
                {
                    _smoke.DrawCircle(at, r * 0.9f, new Color(SmokeLight, a));
                }
                else
                {
                    _smoke.DrawCircle(at + new Vector2(-r * 0.3f, -r * 0.3f), r * 0.32f, new Color(1f, 1f, 1f, a * a * 0.85f));
                }
            }
        }
    }

    // 加色那层：脚下法阵、往胸口收的紫光、弹出来时四散的星。
    private void DrawGlow()
    {
        DrawSigil();

        var chest = Chest;
        foreach (var m in _motes)
        {
            var t = (_t - m.Delay) / m.Life;
            if (t <= 0f || t >= 1f)
            {
                continue;
            }

            var e = t * t;
            var at = m.From.Lerp(chest, e);
            var tail = m.From.Lerp(chest, Mathf.Max(0f, e - 0.18f));
            var color = (m.Delay > 0.11f ? Pink : Violet) with { A = Mathf.Sin(t * Mathf.Pi) };
            _glow.DrawLine(tail, at, color, m.Size, true);
            _glow.DrawCircle(at, m.Size * 0.8f, new Color(1f, 0.9f, 1f, color.A));
        }

        foreach (var s in _stars)
        {
            var age = _t - ShrinkEnd;
            var t = age / s.Life;
            if (age <= 0f || t >= 1f)
            {
                continue;
            }

            var at = s.From + s.Velocity * age + new Vector2(0f, 420f * _k * age * age);
            var a = 1f - t * t;
            var r = s.Size * (1f - 0.4f * t);
            var spin = _t * 6f + s.Size;
            DrawStar(at, r, spin, new Color(1f, 0.8f, 1f, a));
            DrawStar(at, r * 0.5f, spin, new Color(1f, 1f, 1f, a));
        }
    }

    // 魔界法阵：压扁的双圈，中间一圈尖刺符文慢慢转，缩小时最亮，弹出后褪掉。
    private void DrawSigil()
    {
        var on = _t < 0.12f ? _t / 0.12f : _t < PopEnd ? 1f : Mathf.Max(0f, 1f - (_t - PopEnd) / (Total - PopEnd));
        if (on <= 0f)
        {
            return;
        }

        var rx = 125f * _k * (0.7f + 0.3f * Mathf.Min(1f, _t / 0.2f));
        var ry = rx * 0.26f;
        Ellipse(rx, ry, new Color(Violet, 0.75f * on), 3f * _k);
        Ellipse(rx * 0.78f, ry * 0.78f, new Color(Pink, 0.55f * on), 2f * _k);
        var spin = _t * 1.6f;
        for (var i = 0; i < 12; i++)
        {
            var a = spin + Mathf.Tau * i / 12f;
            var inner = _feet + new Vector2(Mathf.Cos(a) * rx * 0.8f, Mathf.Sin(a) * ry * 0.8f);
            var outer = _feet + new Vector2(Mathf.Cos(a + 0.12f) * rx * 0.98f, Mathf.Sin(a + 0.12f) * ry * 0.98f);
            _glow.DrawLine(inner, outer, new Color(1f, 0.75f, 1f, 0.8f * on), 2.5f * _k, true);
        }

        _glow.DrawSetTransform(_feet, 0f, new Vector2(1f, 0.26f));
        _glow.DrawCircle(Vector2.Zero, rx * 0.9f, new Color(Violet, 0.12f * on));
        _glow.DrawSetTransform(Vector2.Zero);
    }

    private void Ellipse(float rx, float ry, Color color, float width)
    {
        var points = new Vector2[41];
        for (var i = 0; i <= 40; i++)
        {
            var a = Mathf.Tau * i / 40f;
            points[i] = _feet + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }

        _glow.DrawPolyline(points, color, width, true);
    }

    private void DrawStar(Vector2 at, float r, float spin, Color color)
    {
        var points = new Vector2[8];
        for (var i = 0; i < 8; i++)
        {
            var a = spin + Mathf.Tau * i / 8f;
            points[i] = at + Vector2.FromAngle(a) * (i % 2 == 0 ? r : r * 0.35f);
        }

        _glow.DrawColoredPolygon(points, color);
    }
}
