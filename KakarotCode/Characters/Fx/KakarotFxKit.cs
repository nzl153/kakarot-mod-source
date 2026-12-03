using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 这个目录下的特效只依赖 Godot，离线预览工程（_tools/fx-preview）直接编译同一份源码。
public static class KakarotFxKit
{
    private static Texture2D _softDot;
    private static Texture2D _ring;
    private static Shader _silhouette;

    public static Texture2D SoftDot => _softDot ??= Radial(new[] { 0f, 0.35f, 1f },
        new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0) });

    // 细环：透明 → 亮边 → 透明。
    public static Texture2D Ring => _ring ??= Radial(new[] { 0f, 0.78f, 0.9f, 1f },
        new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0) });

    private static Texture2D Radial(float[] offsets, Color[] colors)
    {
        return new GradientTexture2D
        {
            Gradient = new Gradient { Offsets = offsets, Colors = colors },
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 128,
            Height = 128,
        };
    }

    public static CanvasItemMaterial Additive() => new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

    // 立绘剪影：按原图 alpha 涂成纯色，用来做变身白闪和残像。
    public static ShaderMaterial Silhouette(Color tint, float amount)
    {
        _silhouette ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec4 tint : source_color = vec4(1.0);
                uniform float amount = 1.0;
                void fragment() {
                    float a = texture(TEXTURE, UV).a;
                    // 乘上 COLOR.a，节点的 modulate 透明度才对剪影生效，淡出才淡得掉。
                    COLOR = vec4(tint.rgb, a * amount * tint.a * COLOR.a);
                }
                """,
        };
        var material = new ShaderMaterial { Shader = _silhouette };
        material.SetShaderParameter("tint", tint);
        material.SetShaderParameter("amount", amount);
        return material;
    }

    // 复制一张立绘的外观（贴图、翻转、偏移），用于叠在它上面或留在原地当残像。
    public static Sprite2D CopyLook(Sprite2D source)
    {
        return new Sprite2D
        {
            Texture = source.Texture,
            Centered = source.Centered,
            Offset = source.Offset,
            FlipH = source.FlipH,
            FlipV = source.FlipV,
        };
    }

    public static void FreeLater(Node node, float seconds)
    {
        if (node.GetTree() == null)
        {
            return;
        }

        node.GetTree().CreateTimer(seconds).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(node))
            {
                node.QueueFree();
            }
        };
    }

    // 像素碎石：方块贴合立绘的像素画风，从脚边升起后被冲开。
    public static void SpawnDebris(Node2D holder, Vector2 ground, int count, float spread, float rise, float life, float delayMax)
    {
        for (var i = 0; i < count; i++)
        {
            var size = Mathf.Lerp(5f, 13f, GD.Randf());
            var shade = Mathf.Lerp(0.55f, 0.85f, GD.Randf());
            var rock = new Polygon2D
            {
                Polygon = new[] { new Vector2(-size, -size), new Vector2(size, -size), new Vector2(size, size), new Vector2(-size, size) * 0.9f },
                Color = new Color(0.42f * shade, 0.36f * shade, 0.32f * shade, 0f),
                Position = ground + new Vector2((GD.Randf() * 2f - 1f) * spread, GD.Randf() * 10f),
                Rotation = GD.Randf() * Mathf.Tau,
            };
            holder.AddChild(rock);

            var delay = GD.Randf() * delayMax;
            var height = rise * Mathf.Lerp(0.45f, 1f, GD.Randf());
            var drift = (GD.Randf() * 2f - 1f) * 18f;
            var tw = rock.CreateTween().SetParallel(true);
            tw.TweenProperty(rock, "color:a", 1f, 0.12f).SetDelay(delay);
            tw.TweenProperty(rock, "position", rock.Position + new Vector2(drift, -height), life)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out).SetDelay(delay);
            tw.TweenProperty(rock, "rotation", rock.Rotation + (GD.Randf() * 2f - 1f) * 2.5f, life).SetDelay(delay);
            tw.TweenProperty(rock, "color:a", 0f, 0.25f).SetDelay(delay + life - 0.2f);
            FreeLater(rock, delay + life + 0.1f);
        }
    }

    // 地面尘土：贴地往两边铺开的一圈淡烟。
    public static void SpawnGroundDust(Node2D holder, Vector2 ground, int count, float reach, Color tint, float life)
    {
        for (var i = 0; i < count; i++)
        {
            var dir = i % 2 == 0 ? 1f : -1f;
            var puff = new Sprite2D
            {
                Texture = SoftDot,
                Modulate = new Color(tint.R, tint.G, tint.B, 0f),
                Position = ground + new Vector2(dir * GD.Randf() * 20f, -6f),
                Scale = new Vector2(0.32f, 0.14f) * Mathf.Lerp(0.8f, 1.3f, GD.Randf()),
            };
            holder.AddChild(puff);
            var to = ground + new Vector2(dir * reach * Mathf.Lerp(0.5f, 1f, GD.Randf()), -Mathf.Lerp(8f, 30f, GD.Randf()));
            var tw = puff.CreateTween().SetParallel(true);
            tw.TweenProperty(puff, "modulate:a", tint.A, 0.08f);
            tw.TweenProperty(puff, "position", to, life).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(puff, "scale", puff.Scale * 2.2f, life).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(puff, "modulate:a", 0f, life * 0.7f).SetDelay(life * 0.3f);
            FreeLater(puff, life + 0.05f);
        }
    }

    // 贴地冲击环：快、薄、淡，压扁成椭圆。
    public static void SpawnGroundRing(Node2D holder, Vector2 ground, Color tint, float radius, float life)
    {
        var ring = new Sprite2D
        {
            Texture = Ring,
            Material = Additive(),
            Modulate = tint,
            Position = ground,
            Scale = new Vector2(0.4f, 0.11f),
        };
        holder.AddChild(ring);
        var end = radius / 64f;
        var tw = ring.CreateTween().SetParallel(true);
        tw.TweenProperty(ring, "scale", new Vector2(end, end * 0.26f), life).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(ring, "modulate:a", 0f, life).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        FreeLater(ring, life + 0.05f);
    }

    // 漫画拟声字：粗黑描边，弹出后略微右移淡掉。
    public static void Onomatopoeia(Node2D layer, Vector2 at, string text, Font font, Color tint)
    {
        var label = new Label
        {
            Text = text,
            ZIndex = 40,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (font != null)
        {
            label.AddThemeFontOverride("font", font);
        }

        label.AddThemeFontSizeOverride("font_size", 64);
        label.AddThemeColorOverride("font_color", Colors.White.Lerp(tint, 0.25f));
        label.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.05f, 0.08f));
        label.AddThemeConstantOverride("outline_size", 16);
        var holder = new Node2D { ZIndex = 40, Rotation = -0.18f };
        layer.AddChild(holder);
        holder.GlobalPosition = at;
        holder.GlobalScale = Vector2.One;
        holder.AddChild(label);
        label.ResetSize();
        label.Position = -label.Size / 2f;
        holder.Scale = new Vector2(1.6f, 1.6f);
        var tw = holder.CreateTween();
        tw.TweenProperty(holder, "scale", Vector2.One, 0.1f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(0.32f);
        tw.TweenProperty(holder, "modulate:a", 0f, 0.2f);
        tw.Parallel().TweenProperty(holder, "position", holder.Position + new Vector2(24f, -8f), 0.2f);
        FreeLater(holder, 0.75f);
    }
}
