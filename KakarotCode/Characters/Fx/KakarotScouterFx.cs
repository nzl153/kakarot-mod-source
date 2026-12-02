using System;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 战斗力探测器：锁定框收拢到敌人身上，旁边的读数一路往上跳；超出量程就爆表，镜片裂开。纯表现，不碰数值。
public partial class KakarotScouterFx : Node2D
{
    private static readonly Color Lens = new(0.35f, 1f, 0.5f);
    private static readonly Color Alarm = new(1f, 0.28f, 0.2f);

    private const float LockSeconds = 0.28f;
    private const float CountSeconds = 1.1f;
    private const float HoldSeconds = 0.9f;
    private const float FadeSeconds = 0.25f;
    private const float CrackAt = 0.78f;

    private Vector2 _half;
    private string _label;
    private long _power;
    private bool _overflow;
    private Font _font;
    private float _t;
    private float _crackedAt = -1f;
    private Vector2[] _crack;
    private RandomNumberGenerator _rng = new();

    public static KakarotScouterFx Show(Node2D layer, Vector2 targetCenter, Vector2 targetSize, string label, long power, bool overflow, Font font)
    {
        var fx = new KakarotScouterFx
        {
            Name = "KakarotScouter",
            ZIndex = 45,
            _half = targetSize / 2f,
            _label = label,
            _power = power,
            _overflow = overflow,
            _font = font ?? ThemeDB.FallbackFont,
        };
        layer.AddChild(fx);
        fx.GlobalPosition = targetCenter;
        fx.GlobalScale = Vector2.One;
        return fx;
    }

    private float End => _crackedAt >= 0f ? _crackedAt + 0.7f : LockSeconds + CountSeconds + HoldSeconds;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_overflow && _crackedAt < 0f && _t >= LockSeconds + CountSeconds * CrackAt)
        {
            _crackedAt = _t;
            _crack = BuildCrack();
        }

        if (_t >= End + FadeSeconds)
        {
            QueueFree();
            return;
        }

        Modulate = new Color(1f, 1f, 1f, _t > End ? 1f - (_t - End) / FadeSeconds : 1f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var cracked = _crackedAt >= 0f;
        var color = cracked && Mathf.PosMod(_t * 14f, 1f) < 0.5f ? Alarm : Lens;
        DrawBrackets(color);
        if (_t >= LockSeconds * 0.8f)
        {
            DrawReadout(cracked);
        }
    }

    private void DrawBrackets(Color color)
    {
        var p = Mathf.Clamp(_t / LockSeconds, 0f, 1f);
        p = 1f - (1f - p) * (1f - p) * (1f - p);
        var half = _half * Mathf.Lerp(2.4f, 1f, p);
        var arm = Mathf.Min(half.X, half.Y) * 0.32f;
        var alpha = Mathf.Lerp(0.2f, 0.95f, p);
        var c = new Color(color, alpha);
        foreach (var sx in new[] { -1f, 1f })
        {
            foreach (var sy in new[] { -1f, 1f })
            {
                var corner = new Vector2(sx * half.X, sy * half.Y);
                DrawLine(corner, corner - new Vector2(sx * arm, 0f), c, 3f);
                DrawLine(corner, corner - new Vector2(0f, sy * arm), c, 3f);
            }
        }

        // 中心的小三角准星，锁定过程中转一圈。
        var spin = (1f - p) * Mathf.Tau + _t * 0.6f;
        var r = 10f;
        var tri = new Vector2[4];
        for (var i = 0; i < 3; i++)
        {
            tri[i] = Vector2.FromAngle(spin + i * Mathf.Tau / 3f) * r;
        }

        tri[3] = tri[0];
        DrawPolyline(tri, new Color(color, alpha * 0.8f), 2f);
    }

    private void DrawReadout(bool cracked)
    {
        var box = new Rect2(new Vector2(-_half.X - 260f, -_half.Y - 10f), new Vector2(240f, 78f));
        var jitter = cracked ? new Vector2(_rng.RandfRange(-3f, 3f), _rng.RandfRange(-2f, 2f)) : Vector2.Zero;
        box.Position += jitter;
        var appear = Mathf.Clamp((_t - LockSeconds * 0.8f) / 0.12f, 0f, 1f);
        var tint = cracked ? Alarm : Lens;

        DrawRect(box, new Color(0.02f, 0.12f, 0.05f, 0.62f * appear));
        DrawRect(box, new Color(tint, 0.85f * appear), false, 2f);
        for (var y = box.Position.Y + 3f; y < box.End.Y; y += 4f)
        {
            DrawLine(new Vector2(box.Position.X + 2f, y), new Vector2(box.End.X - 2f, y), new Color(tint, 0.06f * appear), 1f);
        }

        // 读数框和锁定框之间的引线。
        DrawLine(new Vector2(box.End.X, box.Position.Y + 20f), new Vector2(-_half.X, -_half.Y * 0.4f), new Color(tint, 0.5f * appear), 1.5f);

        DrawString(_font, box.Position + new Vector2(12f, 24f), _label, HorizontalAlignment.Left, -1, 18, new Color(tint, appear));
        DrawString(_font, box.Position + new Vector2(12f, 64f), CurrentNumber(cracked), HorizontalAlignment.Left, -1, 36, new Color(cracked ? Alarm : new Color(1f, 0.55f, 0.2f), appear));

        if (cracked)
        {
            DrawCrack(box);
        }
    }

    private string CurrentNumber(bool cracked)
    {
        if (cracked)
        {
            // 爆表：数字乱跳，然后定格成一串 9。
            return _t - _crackedAt > 0.35f ? "999999999" : _rng.RandiRange(100000000, 999999999).ToString();
        }

        var p = Mathf.Clamp((_t - LockSeconds) / CountSeconds, 0f, 1f);
        var eased = 1f - Mathf.Pow(1f - p, 3f);
        var value = (long)(_power * eased);
        if (p < 1f && value > 10)
        {
            // 末两位乱跳，像仪器在扫描。
            value = value / 100 * 100 + _rng.RandiRange(0, 99);
        }

        return value.ToString();
    }

    private Vector2[] BuildCrack()
    {
        var points = new Vector2[9];
        var at = new Vector2(_rng.RandfRange(0.35f, 0.65f), _rng.RandfRange(0.3f, 0.7f));
        points[0] = at;
        for (var i = 1; i < points.Length; i++)
        {
            var angle = i * Mathf.Tau / (points.Length - 1) + _rng.RandfRange(-0.3f, 0.3f);
            points[i] = at + Vector2.FromAngle(angle) * _rng.RandfRange(0.35f, 0.8f);
        }

        return points;
    }

    private void DrawCrack(Rect2 box)
    {
        var since = _t - _crackedAt;
        var center = box.Position + box.Size * _crack[0];
        if (since < 0.12f)
        {
            DrawRect(box.Grow(4f), new Color(1f, 1f, 1f, 0.7f * (1f - since / 0.12f)));
        }

        for (var i = 1; i < _crack.Length; i++)
        {
            var end = box.Position + box.Size * _crack[i];
            end = new Vector2(Mathf.Clamp(end.X, box.Position.X, box.End.X), Mathf.Clamp(end.Y, box.Position.Y, box.End.Y));
            var mid = center.Lerp(end, 0.5f) + new Vector2(0f, (i % 2 == 0 ? 1f : -1f) * 4f);
            var c = new Color(1f, 1f, 1f, 0.9f);
            DrawLine(center, mid, c, 1.6f);
            DrawLine(mid, end, c, 1.2f);
        }
    }
}
