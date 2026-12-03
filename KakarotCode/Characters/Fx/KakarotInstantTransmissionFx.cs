using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 瞬间移动：漫画式的「竖条错位」消失，配拟声字；一拍后在侧边由错开的细条拼回来，再滑回原位。
public static class KakarotInstantTransmissionFx
{
    public const float VanishSeconds = 0.2f;
    public const float GapSeconds = 0.14f;
    public const float AppearSeconds = 0.18f;
    public const float TotalSeconds = VanishSeconds + GapSeconds + AppearSeconds + 0.2f;

    private const int StripCount = 96;
    private const float MaxShift = 0.07f;

    private static Shader _strips;

    // shift：细条上下错开的程度；cut：消失掉的细条比例；flash：往白色剪影靠的程度。
    private static ShaderMaterial Strips(float seed)
    {
        _strips ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform float strips = 18.0;
                uniform float shift = 0.0;
                uniform float cut = 0.0;
                uniform float flash = 0.0;
                uniform float seed = 0.0;
                uniform float max_shift = 0.09;
                uniform vec4 tint : source_color = vec4(0.85, 0.95, 1.0, 1.0);
                float hash(float n) { return fract(sin(n * 12.9898 + seed * 78.233) * 43758.5453); }
                void fragment() {
                    float row = floor(UV.x * strips);
                    float dir = hash(row) * 2.0 - 1.0;
                    vec2 uv = UV - vec2(0.0, dir * shift * max_shift);
                    vec4 c = texture(TEXTURE, uv);
                    if (uv.y < 0.0 || uv.y > 1.0) { c.a = 0.0; }
                    // 细条之间留一道细缝，读起来才是「一条一条」。
                    float gap = step(0.22, fract(UV.x * strips));
                    float gone = step(hash(row + 31.0), cut);
                    float keep = mix(1.0, gap, clamp(shift * 3.0, 0.0, 1.0)) * (1.0 - gone);
                    c.rgb = mix(c.rgb, tint.rgb, flash);
                    COLOR = vec4(c.rgb, c.a * keep * COLOR.a);
                }
                """,
        };
        var material = new ShaderMaterial { Shader = _strips };
        material.SetShaderParameter("strips", (float)StripCount);
        material.SetShaderParameter("max_shift", MaxShift);
        material.SetShaderParameter("seed", seed);
        return material;
    }

    // layer：立绘的父节点。重新出现在身后一小步，再滑回原位。
    // text 为拟声字，传空就不画；font 跟着游戏语言走。
    public static void Play(Node2D layer, Sprite2D model, string text, Font font, Color? tint = null)
    {
        var ki = tint ?? new Color(0.7f, 0.9f, 1f);
        var restPos = model.GlobalPosition;
        var size = model.GetRect().Size * model.GlobalScale.Abs();
        var center = model.ToGlobal(model.GetRect().GetCenter());
        var offset = new Vector2((model.FlipH ? 1f : -1f) * size.Y * 0.19f, 0f);

        var strip = KakarotFxKit.CopyLook(model);
        strip.ZIndex = model.ZIndex + 1;
        strip.Material = Strips(GD.Randf() * 100f);
        layer.AddChild(strip);
        strip.GlobalPosition = restPos;
        strip.GlobalScale = model.GlobalScale;
        var mat = (ShaderMaterial)strip.Material;
        mat.SetShaderParameter("tint", ki.Lerp(Colors.White, 0.6f));
        model.Modulate = new Color(model.Modulate, 0f);

        void Set(string name, float v) => mat.SetShaderParameter(name, v);

        // 消失：细条上下抖开、闪两下，一条条掉没。
        var tw = strip.CreateTween();
        tw.TweenMethod(Callable.From<float>(t =>
        {
            Set("shift", Mathf.Clamp(t * 1.6f, 0f, 1f));
            Set("cut", Mathf.Clamp((t - 0.35f) / 0.65f, 0f, 1f));
            Set("flash", t < 0.5f ? t * 1.2f : 0.6f);
            // 换种子让错位每两帧跳一次，有漫画格的顿挫感。
            Set("seed", Mathf.Floor(t * 5f) * 7.3f);
        }), 0f, 1f, VanishSeconds);
        SpeedLines(layer, center, size, ki);
        if (!string.IsNullOrEmpty(text))
        {
            KakarotFxKit.Onomatopoeia(layer, center + new Vector2(size.X * (model.FlipH ? -0.3f : 0.3f), -size.Y * 0.32f), text, font, ki);
        }

        // 出现：在侧边由错开的细条「咔」地对齐，再滑回原位。
        var appearAt = restPos + offset;
        tw.TweenCallback(Callable.From(() => strip.GlobalPosition = appearAt));
        tw.TweenInterval(GapSeconds);
        tw.TweenMethod(Callable.From<float>(t =>
        {
            Set("shift", 1f - t);
            Set("cut", Mathf.Clamp(1f - t * 2f, 0f, 1f));
            Set("flash", 0.6f * (1f - t));
            Set("seed", Mathf.Floor(t * 4f) * 5.1f + 3f);
        }), 0f, 1f, AppearSeconds);
        tw.TweenProperty(strip, "global_position", restPos, 0.2f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(model))
            {
                model.Modulate = new Color(model.Modulate, 1f);
                KakarotAfterimageFx.Reappear(model, 0.01f);
            }

            strip.QueueFree();
        }));

        KakarotFxKit.FreeLater(strip, TotalSeconds + 0.5f);
    }

    // 竖向速度线：从身体处往上下拉出的白线，一闪就散。
    private static void SpeedLines(Node2D layer, Vector2 center, Vector2 size, Color tint)
    {
        var holder = new Node2D { ZIndex = 31 };
        layer.AddChild(holder);
        holder.GlobalPosition = center;
        holder.GlobalScale = Vector2.One;
        for (var i = 0; i < 14; i++)
        {
            var y = Mathf.Lerp(-0.3f, 0.3f, GD.Randf()) * size.Y;
            var x0 = Mathf.Lerp(-0.16f, 0.16f, GD.Randf()) * size.X;
            var len = Mathf.Lerp(0.35f, 0.7f, GD.Randf()) * size.Y;
            var side = i % 2 == 0 ? 1f : -1f;
            var line = new Line2D
            {
                Width = Mathf.Lerp(1.5f, 4f, GD.Randf()),
                DefaultColor = Colors.White.Lerp(tint, 0.3f) with { A = 0.85f },
                Material = KakarotFxKit.Additive(),
                Points = new[] { new Vector2(x0, y), new Vector2(x0, y) },
            };
            holder.AddChild(line);
            var end = new Vector2(x0, y + side * len);
            var lt = line.CreateTween();
            lt.TweenInterval(GD.Randf() * 0.06f);
            lt.TweenMethod(Callable.From<float>(t => line.SetPointPosition(1, new Vector2(x0, y).Lerp(end, t))), 0f, 1f, 0.1f)
                .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            lt.TweenMethod(Callable.From<float>(t => line.SetPointPosition(0, new Vector2(x0, y).Lerp(end, t))), 0f, 1f, 0.14f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }

        KakarotFxKit.FreeLater(holder, 0.4f);
    }
}
