using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 巨猿火焰：悟空身后升起一个半透明的金色巨猿虚影（抠自巨猿火焰卡图），张嘴朝敌人喷出火柱。
public static class KakarotGreatApeFx
{
    private const float HeightRatio = 1.6f;
    private const float RiseSeconds = 0.2f;
    private const float FlameAt = 0.22f;
    private const float HoldUntil = 0.95f;
    private const float FadeSeconds = 0.32f;

    private static Shader _shader;

    // mouthUv：巨猿图里嘴的位置（0~1），图朝右画。
    public static void Roar(Node2D layer, Sprite2D model, Texture2D ape, Vector2 mouthUv, Vector2 target, float flameSeconds)
    {
        var facing = model.FlipH ? -1f : 1f;
        var bodyHeight = model.Texture.GetHeight() * model.GlobalScale.Y;
        var scale = bodyHeight * HeightRatio / ape.GetHeight();
        var ground = model.GlobalPosition + new Vector2(0f, model.Texture.GetHeight() * model.GlobalScale.Y * 0.5f);
        var center = ground + new Vector2(-facing * bodyHeight * 0.15f, -ape.GetHeight() * scale * 0.5f + bodyHeight * 0.06f);

        _shader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec4 tint : source_color = vec4(1.0, 0.62, 0.28, 1.0);
                uniform float amount = 0.0;
                void fragment() {
                    vec4 c = texture(TEXTURE, UV);
                    // 偏暖的虚影；图是从卡图里抠的，左右下三边都被卡框裁断，三边都渐隐。
                    vec3 col = mix(c.rgb, tint.rgb, 0.35) * 1.1;
                    float fade = smoothstep(1.0, 0.7, UV.y) * smoothstep(0.0, 0.16, UV.x) * smoothstep(1.0, 0.84, UV.x);
                    COLOR = vec4(col, c.a * amount * fade);
                }
                """,
        };
        var material = new ShaderMaterial { Shader = _shader };
        var sprite = new Sprite2D { Texture = ape, FlipH = model.FlipH, Material = material };
        layer.AddChild(sprite);
        // 排在立绘前面绘制，也就是在悟空身后。
        layer.MoveChild(sprite, model.GetIndex());
        sprite.GlobalScale = Vector2.One * scale * 0.92f;
        sprite.GlobalPosition = center + new Vector2(0f, bodyHeight * 0.12f);

        var tw = sprite.CreateTween().SetParallel(true);
        tw.TweenMethod(Callable.From<float>(v => material.SetShaderParameter("amount", v)), 0f, 0.62f, RiseSeconds);
        tw.TweenProperty(sprite, "global_position", center, RiseSeconds).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(sprite, "global_scale", Vector2.One * scale, RiseSeconds).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        // 吼的那一下胀一点再收回。
        tw.Chain().TweenProperty(sprite, "global_scale", Vector2.One * scale * 1.04f, 0.06f);
        tw.Chain().TweenProperty(sprite, "global_scale", Vector2.One * scale, 0.12f);
        tw.Chain().TweenInterval(HoldUntil - RiseSeconds - 0.18f);
        tw.Chain().TweenMethod(Callable.From<float>(v => material.SetShaderParameter("amount", v)), 0.62f, 0f, FadeSeconds);
        KakarotFxKit.FreeLater(sprite, HoldUntil + FadeSeconds + 0.05f);

        var uv = new Vector2(model.FlipH ? 1f - mouthUv.X : mouthUv.X, mouthUv.Y);
        var mouth = center + (uv - new Vector2(0.5f, 0.5f)) * new Vector2(ape.GetWidth(), ape.GetHeight()) * scale;
        layer.GetTree().CreateTimer(FlameAt).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                KakarotStrikeFx.FlameBreath(layer, mouth, target, flameSeconds, 1.5f);
            }
        };
    }
}
