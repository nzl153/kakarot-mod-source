using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 打击帧：大招命中那一下，整屏换成两三帧高反差剪影（暗底亮影 → 亮底暗影 → 暗底亮影），龙珠动画里常用的手法。
// 只给少数大招用，一次 0.1 秒左右，不做白屏。
public partial class KakarotImpactFrame : CanvasLayer
{
    private static Shader _shader;

    private static readonly float[] Frames = { 0.034f, 0.034f, 0.04f };

    private ShaderMaterial _material;
    private float _t;
    private float _strength;

    public static void Play(Node anyNode, float strength = 0.88f)
    {
        var root = anyNode?.GetTree()?.Root;
        if (root == null)
        {
            return;
        }

        root.GetNodeOrNull<KakarotImpactFrame>("KakarotImpactFrame")?.QueueFree();
        _shader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
                uniform vec3 shade_bg : source_color;
                uniform vec3 shade_fg : source_color;
                uniform float strength = 1.0;
                float luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }
                void fragment() {
                    // 阈值跟着整屏平均亮度走，背景不会被一起提亮。
                    float mean = 0.0;
                    for (int x = 0; x < 5; x++) {
                        for (int y = 0; y < 4; y++) {
                            mean += luma(texture(screen_tex, vec2((float(x) + 0.5) / 5.0, (float(y) + 0.5) / 4.0)).rgb);
                        }
                    }
                    float cut = clamp(mean / 20.0 + 0.16, 0.3, 0.82);
                    float m = smoothstep(cut - 0.05, cut + 0.05, luma(texture(screen_tex, SCREEN_UV).rgb));
                    // 整屏偏亮时剪影提不干净，干脆淡掉不播。
                    COLOR = vec4(mix(shade_bg, shade_fg, m), strength * (1.0 - smoothstep(0.42, 0.55, mean / 20.0)));
                }
                """,
        };

        var frame = new KakarotImpactFrame { Name = "KakarotImpactFrame", Layer = 90, _strength = strength };
        frame._material = new ShaderMaterial { Shader = _shader };
        var rect = new ColorRect { Material = frame._material, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        frame.AddChild(rect);
        frame.Apply(0);
        root.AddChild(frame);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        var index = 0;
        var local = _t;
        while (index < Frames.Length && local >= Frames[index])
        {
            local -= Frames[index];
            index++;
        }

        if (index >= Frames.Length)
        {
            QueueFree();
            return;
        }

        Apply(index);
    }

    private void Apply(int index)
    {
        var dark = new Color(0.07f, 0.03f, 0.03f);
        var light = new Color(1f, 0.95f, 0.86f);
        var inverted = index % 2 == 1;
        _material.SetShaderParameter("shade_bg", inverted ? light : dark);
        _material.SetShaderParameter("shade_fg", inverted ? dark : light);
        _material.SetShaderParameter("strength", _strength);
    }
}
