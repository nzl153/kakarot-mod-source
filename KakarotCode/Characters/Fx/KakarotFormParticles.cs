using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

public enum KakarotParticleStyle
{
    None,
    Kaioken,
    UltraInstinctOmen,
    PerfectUltraInstinct,
}

// 形态常驻粒子：界王拳往上窜的火星，自在极意缓缓升起的银色光点。前后各一层，夹住人物。
public static class KakarotFormParticles
{
    // 坐标按气焰节点的本地空间：约等于参考缩放下的屏幕像素，原点在立绘中心。
    public static CpuParticles2D Create(string name)
    {
        var particles = new CpuParticles2D
        {
            Name = name,
            Emitting = false,
            Texture = KakarotFxKit.SoftDot,
            Material = KakarotFxKit.Additive(),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            LocalCoords = false,
            Direction = new Vector2(0f, -1f),
            Spread = 18f,
        };
        var shrink = new Curve();
        shrink.AddPoint(new Vector2(0f, 0.4f));
        shrink.AddPoint(new Vector2(0.2f, 1f));
        shrink.AddPoint(new Vector2(1f, 0f));
        particles.ScaleAmountCurve = shrink;
        return particles;
    }

    public static void Apply(CpuParticles2D particles, KakarotParticleStyle style, float density = 1f)
    {
        if (style == KakarotParticleStyle.None)
        {
            particles.Emitting = false;
            return;
        }

        Color head, tail;
        switch (style)
        {
            case KakarotParticleStyle.Kaioken:
                particles.Amount = Mathf.Max(1, (int)(56 * density));
                particles.Lifetime = 0.9;
                particles.EmissionRectExtents = new Vector2(70f, 120f);
                particles.Position = new Vector2(0f, 40f);
                particles.InitialVelocityMin = 90f;
                particles.InitialVelocityMax = 190f;
                particles.Gravity = new Vector2(0f, -160f);
                particles.ScaleAmountMin = 0.12f;
                particles.ScaleAmountMax = 0.24f;
                particles.Spread = 14f;
                head = new Color(1f, 0.82f, 0.55f, 1f);
                tail = new Color(0.9f, 0.08f, 0.12f, 0f);
                break;
            case KakarotParticleStyle.UltraInstinctOmen:
                particles.Amount = Mathf.Max(1, (int)(30 * density));
                particles.Lifetime = 1.8;
                particles.EmissionRectExtents = new Vector2(80f, 130f);
                particles.Position = new Vector2(0f, 30f);
                particles.InitialVelocityMin = 20f;
                particles.InitialVelocityMax = 55f;
                particles.Gravity = new Vector2(0f, -25f);
                particles.ScaleAmountMin = 0.1f;
                particles.ScaleAmountMax = 0.2f;
                particles.Spread = 35f;
                head = new Color(0.95f, 0.98f, 1f, 1f);
                tail = new Color(0.55f, 0.75f, 1f, 0f);
                break;
            default:
                particles.Amount = Mathf.Max(1, (int)(44 * density));
                particles.Lifetime = 1.6;
                particles.EmissionRectExtents = new Vector2(85f, 140f);
                particles.Position = new Vector2(0f, 25f);
                particles.InitialVelocityMin = 30f;
                particles.InitialVelocityMax = 75f;
                particles.Gravity = new Vector2(0f, -40f);
                particles.ScaleAmountMin = 0.12f;
                particles.ScaleAmountMax = 0.26f;
                particles.Spread = 30f;
                head = new Color(1f, 1f, 1f, 1f);
                tail = new Color(0.45f, 0.85f, 1f, 0f);
                break;
        }

        var ramp = new Gradient();
        ramp.SetColor(0, new Color(head, 0f));
        ramp.SetColor(1, tail);
        ramp.AddPoint(0.12f, head);
        particles.ColorRamp = ramp;
        particles.Emitting = true;
    }
}
