#nullable disable
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

/// <summary>屏幕上方的台词字幕：两头渐隐的暗带，说话人小字在上，台词逐字打出。字体借游戏自带的衬线体。</summary>
public static class KakarotLineCaption
{
    private static readonly Color Paper = new(0.98f, 0.95f, 0.9f);
    private static readonly Color Shade = new(0.03f, 0.02f, 0.04f);

    public static void Show(string speaker, string line, Color accent, float seconds, string lang)
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            return;
        }

        var (lineFont, nameFont) = Fonts(lang, tree.Root);
        var layer = new CanvasLayer { Name = "KakarotLineCaption", Layer = 90 };
        tree.Root.AddChild(layer);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = Colors.Transparent };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        var band = new TextureRect
        {
            Texture = Fade(Shade, 0.62f),
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0.18f, AnchorRight = 0.82f, AnchorTop = 0.15f, AnchorBottom = 0.15f,
            OffsetTop = -62f, OffsetBottom = 62f,
        };
        root.AddChild(band);
        foreach (var y in new[] { 0f, 1f })
        {
            band.AddChild(new TextureRect
            {
                Texture = Fade(accent, 0.75f),
                StretchMode = TextureRect.StretchModeEnum.Scale,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorLeft = 0.12f, AnchorRight = 0.88f, AnchorTop = y, AnchorBottom = y,
                OffsetTop = y == 0f ? 0f : -1.5f, OffsetBottom = y == 0f ? 1.5f : 0f,
            });
        }

        var name = Text(speaker, nameFont, 22, accent.Lerp(Paper, 0.25f), 3);
        name.AnchorTop = name.AnchorBottom = 0.15f;
        name.OffsetTop = -50f;
        name.OffsetBottom = -18f;
        root.AddChild(name);

        var words = Text(line, lineFont, 40, Paper, 0);
        words.AnchorTop = words.AnchorBottom = 0.15f;
        words.OffsetTop = -16f;
        words.OffsetBottom = 44f;
        words.VisibleRatio = 0f;
        root.AddChild(words);

        band.PivotOffset = new Vector2(0f, 62f);
        band.Scale = new Vector2(1f, 0.4f);
        var tw = root.CreateTween();
        tw.TweenProperty(root, "modulate", Colors.White, 0.3f);
        tw.Parallel().TweenProperty(band, "scale", Vector2.One, 0.35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(words, "visible_ratio", 1f, Mathf.Clamp(line.Length * 0.06f, 0.4f, 1.2f));
        tw.TweenInterval(seconds);
        tw.TweenProperty(root, "modulate:a", 0f, 0.6f);
        tw.Parallel().TweenProperty(root, "position:y", -10f, 0.6f).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(layer.QueueFree));
    }

    private static Label Text(string text, Font font, int size, Color color, int spacing)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0f, AnchorRight = 1f,
        };
        if (font != null)
        {
            label.AddThemeFontOverride("font", spacing == 0 ? font : new FontVariation { BaseFont = font, SpacingGlyph = spacing });
        }

        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Shade with { A = 0.85f });
        label.AddThemeConstantOverride("outline_size", size / 6);
        label.AddThemeColorOverride("font_shadow_color", Shade with { A = 0.55f });
        label.AddThemeConstantOverride("shadow_offset_y", 3);
        label.AddThemeConstantOverride("shadow_outline_size", size / 4);
        return label;
    }

    // 横向两头透明、中间实的渐变条。
    private static GradientTexture1D Fade(Color c, float alpha) => new()
    {
        Gradient = new Gradient
        {
            Offsets = [0f, 0.3f, 0.7f, 1f],
            Colors = [c with { A = 0f }, c with { A = alpha }, c with { A = alpha }, c with { A = 0f }],
        },
        Width = 256,
    };

    // 台词用游戏自带的衬线粗体，说话人用细一档的；缺字时退回界面字体。
    private static (Font Line, Font Name) Fonts(string lang, Node root)
    {
        var (line, name) = lang switch
        {
            "zhs" => ("zhs/SourceHanSerifSC-Bold.otf", "zhs/SourceHanSerifSC-Medium.otf"),
            "zht" => ("zht/SourceHanSerifTC-Bold.otf", "zht/SourceHanSerifTC-Medium.otf"),
            "jpn" => ("jpn/NotoSansCJKjp-Bold.otf", "jpn/NotoSansCJKjp-Medium.otf"),
            "kor" => ("kor/GyeonggiCheonnyeonBatangBold.ttf", "kor/GyeonggiCheonnyeonBatangBold.ttf"),
            "rus" => ("rus/FiraSansExtraCondensed-Bold.ttf", "rus/FiraSansExtraCondensed-Italic.ttf"),
            _ => ("spectral_bold.ttf", "bitter_medium_italic.ttf"),
        };
        var ui = UiFont(root);
        return (Load(line, ui), Load(name, ui));
    }

    private static Font Load(string file, Font fallback)
    {
        var path = "res://fonts/" + file;
        if (!ResourceLoader.Exists(path) || ResourceLoader.Load<Font>(path) is not { } font)
        {
            return fallback;
        }

        return fallback == null ? font : new FontVariation { BaseFont = font, Fallbacks = [fallback] };
    }

    private static Font UiFont(Node root)
    {
        foreach (var n in root.FindChildren("*", "Label", true, false))
        {
            if (n is Label l && l.IsVisibleInTree())
            {
                return l.GetThemeFont("font");
            }
        }

        return null;
    }
}
