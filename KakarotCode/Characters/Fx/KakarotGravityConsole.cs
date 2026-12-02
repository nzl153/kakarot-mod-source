using System;
using System.Collections.Generic;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 选人界面的重力修行面板，做成布尔玛的万能胶囊：横放的白色胶囊，两头的漆色和编号跟着档位换，
// 正面观察窗里是重力读数和表盘；胶囊下面弹出一块屏幕写说明。换档时胶囊「砰」一团白烟。
// 只管画和动画，文字由调用方按语言组好再传进来；左右箭头由调用方塞进 LeftSlot / RightSlot。
public partial class KakarotGravityConsole : Control
{
    public const float PanelWidth = 540f;
    private const float CapsuleHeight = 112f;
    private const float CapWidth = 96f;
    private const float ScreenTop = 80f;
    private const float BodyTop = 44f;
    private const float BodyPadding = 38f;

    private static readonly int[] Gravity = { 1, 10, 50, 100 };
    private static readonly float[] DialFraction = { 0.04f, 0.38f, 0.7f, 0.96f };

    private static readonly Color Enamel = new(0.96f, 0.95f, 0.91f);
    private static readonly Color Metal = new(0.66f, 0.69f, 0.74f);
    private static readonly Color Ink = new(0.1f, 0.13f, 0.22f);
    private static readonly Color CorpBlue = new(0.17f, 0.38f, 0.78f);

    // 胶囊两头的漆色：关闭是素灰，十倍蓝，五十倍橙，百倍红。
    private static readonly Color[] CapPaint =
    {
        new(0.6f, 0.63f, 0.68f),
        new(0.2f, 0.45f, 0.86f),
        new(0.96f, 0.52f, 0.12f),
        new(0.86f, 0.13f, 0.13f),
    };

    private static readonly Color[] LedColor =
    {
        new(0.35f, 1f, 0.55f),
        new(1f, 0.78f, 0.25f),
        new(1f, 0.5f, 0.15f),
        new(1f, 0.2f, 0.12f),
    };

    private RichTextLabel _title;
    private RichTextLabel _body;
    private Font _font;
    private int _level;
    private int _capLevel;
    private float _shown = 1f;
    private float _dial = 0.04f;
    private float _height = 260f;
    private float _unfold = 1f;
    private float _pop = 1f;
    private float _time;
    private Tween _tween;
    private Tween _joltTween;
    private float _jolt;
    private Control _content;
    private Control _screen;
    private Control _smoke;
    private readonly List<Puff> _puffs = new();
    private int _puffSeed;

    public Control LeftSlot { get; private set; }
    public Control RightSlot { get; private set; }

    // 档位变化（旧档，新档），调用方用来做选人背景的下压震动。
    public event Action<int, int> LevelChanged;

    private struct Puff
    {
        public Vector2 From;
        public Vector2 Velocity;
        public float Radius;
        public float Age;
        public float Life;
    }

    public static KakarotGravityConsole Create(Font regular, Font bold)
    {
        var console = new KakarotGravityConsole
        {
            Name = "KakarotGravityConsole",
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(PanelWidth, 260f),
            _font = bold ?? regular ?? ThemeDB.FallbackFont,
        };

        console._content = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(PanelWidth, 2000f) };
        console.AddChild(console._content);

        // 屏幕单独裁剪，弹开动画时文字不会露到屏幕外面；烟要飘出面板，所以面板本身不裁。
        console._screen = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(0f, CapsuleHeight),
            Size = new Vector2(PanelWidth, 0f),
            ClipContents = true,
        };
        console._content.AddChild(console._screen);

        console._title = MakeLabel(regular, bold, 21);
        console._title.HorizontalAlignment = HorizontalAlignment.Center;
        console._title.Position = new Vector2(24f, 8f);
        console._title.Size = new Vector2(PanelWidth - 48f, 30f);
        console._screen.AddChild(console._title);

        console._body = MakeLabel(regular, bold, 21);
        console._body.Position = new Vector2(BodyPadding, BodyTop);
        console._body.Size = new Vector2(PanelWidth - BodyPadding * 2f, 200f);
        console._body.AddThemeConstantOverride("line_separation", 4);
        console._screen.AddChild(console._body);

        console.LeftSlot = new Control { MouseFilter = MouseFilterEnum.Pass, Position = new Vector2(CapWidth / 2f - 34f, CapsuleHeight / 2f - 32f), Size = new Vector2(64f, 64f) };
        console.RightSlot = new Control { MouseFilter = MouseFilterEnum.Pass, Position = new Vector2(PanelWidth - CapWidth / 2f - 30f, CapsuleHeight / 2f - 32f), Size = new Vector2(64f, 64f) };
        console._content.AddChild(console.LeftSlot);
        console._content.AddChild(console.RightSlot);

        console._smoke = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(PanelWidth, CapsuleHeight) };
        console._smoke.Draw += console.DrawSmoke;
        console.AddChild(console._smoke);
        return console;
    }

    private static RichTextLabel MakeLabel(Font regular, Font bold, int size)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (regular != null)
        {
            label.AddThemeFontOverride("normal_font", regular);
        }

        if (bold != null)
        {
            label.AddThemeFontOverride("bold_font", bold);
        }

        label.AddThemeFontSizeOverride("normal_font_size", size);
        label.AddThemeFontSizeOverride("bold_font_size", size);
        label.AddThemeColorOverride("default_color", new Color(0.93f, 0.91f, 0.86f));
        return label;
    }

    // level：0 关闭、1 十倍、2 五十倍、3 百倍。animate=false 用于第一次打开面板：胶囊砰地弹开，屏幕往下展开。
    public void SetLevel(int level, string titleBbcode, string bodyBbcode, bool animate)
    {
        var previous = _level;
        _level = Math.Clamp(level, 0, 3);
        _title.Text = GoldTags(titleBbcode);
        bodyBbcode = GoldTags(bodyBbcode);

        _tween?.Kill();
        if (!animate)
        {
            _body.Text = bodyBbcode;
            _shown = Gravity[_level];
            _dial = DialFraction[_level];
            _capLevel = _level;
            _unfold = 0f;
            CallDeferred(MethodName.Open);
            return;
        }

        var from = _shown;
        _tween = CreateTween();
        _tween.SetParallel(true);
        _tween.TweenMethod(Callable.From<float>(v => { _shown = v; QueueRedraw(); }), from, (float)Gravity[_level], 0.38f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _tween.TweenMethod(Callable.From<float>(v => { _dial = v; QueueRedraw(); }), _dial, DialFraction[_level], 0.55f)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        var fade = _body.CreateTween();
        fade.TweenProperty(_body, "modulate:a", 0f, 0.08f);
        fade.TweenCallback(Callable.From(() =>
        {
            _body.Text = bodyBbcode;
            FitHeight(true);
        }));
        fade.TweenProperty(_body, "modulate:a", 1f, 0.14f);

        if (previous != _level)
        {
            Poof();
            if (_level > previous)
            {
                Jolt(_level);
            }

            LevelChanged?.Invoke(previous, _level);
        }
    }

    // 游戏文案里的 [gold] 是官方标签控件才认的写法，这里是普通 RichTextLabel，换成同色的 color。
    private static string GoldTags(string text) => text.Replace("[gold]", "[color=#efc75e]").Replace("[/gold]", "[/color]");

    private void Open()
    {
        FitHeight(false);
        Poof();
        var tw = CreateTween();
        tw.TweenInterval(0.08f);
        tw.TweenMethod(Callable.From<float>(SetUnfold), 0f, 1f, 0.32f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private void SetUnfold(float v)
    {
        _unfold = v;
        ApplyHeight();
    }

    // 万能胶囊的「砰」：一圈白烟把胶囊盖住，烟最浓的时候换上新档位的漆色，胶囊跟着一缩一弹。
    private void Poof()
    {
        var center = new Vector2(PanelWidth / 2f, CapsuleHeight / 2f);
        for (var i = 0; i < 16; i++)
        {
            var angle = Mathf.Tau * (i + Noise(i) * 0.6f) / 16f;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.42f);
            _puffs.Add(new Puff
            {
                From = center + new Vector2(dir.X * 190f, dir.Y * 70f) * (0.35f + Noise(i + 40) * 0.5f),
                Velocity = dir * (70f + Noise(i + 80) * 90f) + new Vector2(0f, -18f),
                Radius = 22f + Noise(i + 120) * 16f,
                Life = 0.34f + Noise(i + 160) * 0.16f,
            });
        }

        _puffSeed += 7;
        var swap = CreateTimer(0.09f);
        swap.Timeout += () =>
        {
            _capLevel = _level;
            QueueRedraw();
        };

        var pop = CreateTween();
        pop.TweenMethod(Callable.From<float>(SetPop), 1f, 0.9f, 0.07f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        pop.TweenMethod(Callable.From<float>(SetPop), 0.9f, 1.05f, 0.1f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        pop.TweenMethod(Callable.From<float>(SetPop), 1.05f, 1f, 0.16f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    private SceneTreeTimer CreateTimer(float seconds) => GetTree().CreateTimer(seconds);

    private float Noise(int i)
    {
        var x = Mathf.Sin((i + _puffSeed) * 12.9898f) * 43758.5453f;
        return x - Mathf.Floor(x);
    }

    private void SetPop(float v)
    {
        _pop = v;
        QueueRedraw();
    }

    // 加重档位时面板被往下一压再弹回。只挪画面不挪节点位置，连点也不会漂。
    private void Jolt(int level)
    {
        var depth = 3f + level * 2.5f;
        _joltTween?.Kill();
        _joltTween = CreateTween();
        _joltTween.TweenMethod(Callable.From<float>(SetJolt), _jolt, depth, 0.05f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _joltTween.TweenMethod(Callable.From<float>(SetJolt), depth, -depth * 0.3f, 0.09f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _joltTween.TweenMethod(Callable.From<float>(SetJolt), -depth * 0.3f, 0f, 0.12f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    private void SetJolt(float y)
    {
        _jolt = y;
        _content.Position = new Vector2(0f, y);
        QueueRedraw();
    }

    private void FitHeight(bool animate)
    {
        var target = CapsuleHeight + BodyTop + _body.GetContentHeight() + 28f;
        if (!animate)
        {
            _height = target;
            ApplyHeight();
            return;
        }

        CreateTween().TweenMethod(Callable.From<float>(v =>
            {
                _height = v;
                ApplyHeight();
            }), _height, target, 0.22f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private float ScreenBottom => Mathf.Lerp(CapsuleHeight - 6f, _height, _unfold);

    private void ApplyHeight()
    {
        var bottom = ScreenBottom;
        Size = new Vector2(PanelWidth, Mathf.Max(CapsuleHeight, bottom));
        _screen.Size = new Vector2(PanelWidth, Mathf.Max(0f, bottom - CapsuleHeight));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _time += dt;
        if (_level >= 2)
        {
            QueueRedraw();
        }

        if (_puffs.Count == 0)
        {
            return;
        }

        for (var i = _puffs.Count - 1; i >= 0; i--)
        {
            var p = _puffs[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _puffs.RemoveAt(i);
                continue;
            }

            _puffs[i] = p;
        }

        _smoke.QueueRedraw();
    }

    public override void _Draw()
    {
        DrawSetTransform(new Vector2(0f, _jolt));
        DrawScreen();

        var center = new Vector2(PanelWidth / 2f, CapsuleHeight / 2f);
        DrawSetTransform(center * (1f - _pop) + new Vector2(0f, _jolt), 0f, new Vector2(_pop, _pop));
        DrawCapsule();
        DrawTopRow();
        DrawWindow(new Rect2(112f, 42f, 214f, 58f));
        DrawDial(new Vector2(376f, 71f), 27f);
    }

    // 胶囊底下弹出来的屏幕：深色玻璃，胶囊公司蓝描边，很淡的扫描线。
    private void DrawScreen()
    {
        var bottom = ScreenBottom;
        if (bottom <= CapsuleHeight)
        {
            return;
        }

        var rect = new Rect2(16f, ScreenTop, PanelWidth - 32f, bottom - ScreenTop);
        var box = new StyleBoxFlat { BgColor = new Color(0.07f, 0.085f, 0.115f, 0.96f), BorderColor = new Color(CorpBlue, 0.85f), AntiAliasing = true };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(30);
        box.CornerDetail = 16;
        DrawStyleBox(box, rect);
        for (var y = CapsuleHeight + 4f; y < bottom - 14f; y += 4f)
        {
            DrawLine(new Vector2(34f, y), new Vector2(PanelWidth - 34f, y), new Color(1f, 1f, 1f, 0.018f), 1f);
        }

        // 胶囊压在屏幕上沿，留一道阴影。
        for (var i = 0; i < 8; i++)
        {
            DrawRect(new Rect2(14f, CapsuleHeight - 4f + i * 2f, PanelWidth - 28f, 2f), new Color(0f, 0f, 0f, 0.28f * (1f - i / 8f)));
        }
    }

    private void DrawCapsule()
    {
        const float w = PanelWidth, h = CapsuleHeight, r = CapsuleHeight / 2f;
        var cap = CapPaint[_capLevel];
        for (var y = 0f; y < h; y += 2f)
        {
            var dy = y + 1f - r;
            var dx = Mathf.Sqrt(Mathf.Max(0f, r * r - dy * dy));
            var left = r - dx;
            var right = w - r + dx;
            var shade = Shade((y + 1f) / h);
            DrawRect(new Rect2(left, y, CapWidth - left, 2f), Tint(cap, shade));
            DrawRect(new Rect2(CapWidth, y, w - CapWidth * 2f, 2f), Tint(Enamel, shade));
            DrawRect(new Rect2(w - CapWidth, y, right - (w - CapWidth), 2f), Tint(cap, shade));
        }

        // 圆柱的高光条和两道金属接缝环。
        DrawRect(new Rect2(CapWidth, h * 0.17f, w - CapWidth * 2f, 5f), new Color(1f, 1f, 1f, 0.55f));
        foreach (var x in new[] { CapWidth - 5f, w - CapWidth - 5f })
        {
            for (var y = 0f; y < h; y += 2f)
            {
                DrawRect(new Rect2(x, y, 10f, 2f), Tint(Metal, Shade((y + 1f) / h)));
            }

            DrawLine(new Vector2(x, 0f), new Vector2(x, h), new Color(Ink, 0.55f), 1.5f);
            DrawLine(new Vector2(x + 10f, 0f), new Vector2(x + 10f, h), new Color(Ink, 0.55f), 1.5f);
        }

        // 两头漆面上的高光，读起来是圆的而不是平的。
        DrawArc(new Vector2(r, r), r - 9f, Mathf.Pi * 1.05f, Mathf.Pi * 1.4f, 10, new Color(1f, 1f, 1f, 0.45f), 4f, true);
        DrawArc(new Vector2(w - r, r), r - 9f, Mathf.Pi * 1.6f, Mathf.Pi * 1.95f, 10, new Color(1f, 1f, 1f, 0.45f), 4f, true);

        var outline = new List<Vector2>();
        for (var i = 0; i <= 24; i++)
        {
            outline.Add(new Vector2(w - r, r) + Vector2.FromAngle(-Mathf.Pi / 2f + Mathf.Pi * i / 24f) * r);
        }

        for (var i = 0; i <= 24; i++)
        {
            outline.Add(new Vector2(r, r) + Vector2.FromAngle(Mathf.Pi / 2f + Mathf.Pi * i / 24f) * r);
        }

        outline.Add(outline[0]);
        DrawPolyline(outline.ToArray(), Ink, 3f, true);
    }

    // 圆柱从上到下的明暗：顶边略暗，上部最亮，往下逐渐压进阴影。
    private static float Shade(float t) => t < 0.22f ? Mathf.Lerp(0.88f, 1.06f, t / 0.22f) : Mathf.Lerp(1.06f, 0.66f, Mathf.Pow((t - 0.22f) / 0.78f, 1.3f));

    private static Color Tint(Color c, float k) => new(Mathf.Min(1f, c.R * k), Mathf.Min(1f, c.G * k), Mathf.Min(1f, c.B * k), c.A);

    // 胶囊正面印的标志和编号，旁边一盏指示灯。
    private void DrawTopRow()
    {
        var mark = new Vector2(124f, 23f);
        DrawCircle(mark, 10f, CorpBlue);
        DrawArc(mark, 5.5f, Mathf.Pi * 0.25f, Mathf.Pi * 1.75f, 16, Colors.White, 3f, true);
        DrawString(_font, new Vector2(140f, 29f), "CAPSULE CORP.", HorizontalAlignment.Left, -1, 15, Ink);
        DrawString(_font, new Vector2(300f, 29f), "No." + Gravity[_capLevel], HorizontalAlignment.Right, 104f, 15, Ink);

        var lamp = new Vector2(420f, 23f);
        var on = _capLevel switch
        {
            0 => 0f,
            1 => 1f,
            2 => Mathf.Sin(_time * Mathf.Tau) > -0.2f ? 1f : 0.25f,
            _ => Mathf.Sin(_time * Mathf.Tau * 2.8f) > 0f ? 1f : 0.2f,
        };
        var color = _capLevel == 0 ? new Color(0.45f, 0.47f, 0.5f) : LedColor[_capLevel];
        if (on > 0.5f)
        {
            DrawCircle(lamp, 13f, new Color(color, 0.22f));
        }

        DrawCircle(lamp, 7.5f, Ink);
        DrawCircle(lamp, 6f, _capLevel == 0 ? color : color.Darkened(0.65f * (1f - on)));
        DrawCircle(lamp + new Vector2(-2f, -2f), 1.8f, new Color(1f, 1f, 1f, 0.7f));
    }

    private void DrawWindow(Rect2 rect)
    {
        var box = new StyleBoxFlat { BgColor = new Color(0.03f, 0.04f, 0.06f), BorderColor = Ink, AntiAliasing = true };
        box.SetBorderWidthAll(3);
        box.SetCornerRadiusAll(12);
        DrawStyleBox(box, rect);
        var color = LedColor[_level];
        DrawRect(rect.Grow(-6f), new Color(color.R, color.G, color.B, 0.06f));

        var value = Mathf.RoundToInt(_shown);
        var text = value.ToString();
        const float digitW = 25f, digitH = 42f, gap = 8f;
        var count = text.Length + 1;
        var width = count * digitW + (count - 1) * gap + 20f;
        var x = rect.Position.X + (rect.Size.X - width) / 2f;
        var y = rect.Position.Y + (rect.Size.Y - digitH) / 2f;

        DrawTimes(new Vector2(x + 7f, y + digitH * 0.62f), color);
        x += 20f;
        foreach (var ch in text)
        {
            DrawSevenSeg(new Rect2(x, y, digitW, digitH), DigitMask(ch), color);
            x += digitW + gap;
        }

        DrawSevenSeg(new Rect2(x, y, digitW, digitH), 0b0111101, color);

        // 玻璃上一道斜反光。
        DrawColoredPolygon(new[]
        {
            rect.Position + new Vector2(18f, 4f), rect.Position + new Vector2(48f, 4f),
            rect.Position + new Vector2(30f, rect.Size.Y - 4f), rect.Position + new Vector2(6f, rect.Size.Y - 4f),
        }, new Color(1f, 1f, 1f, 0.05f));
    }

    private void DrawTimes(Vector2 center, Color color)
    {
        const float r = 6f;
        DrawLine(center + new Vector2(-r, -r), center + new Vector2(r, r), color, 3f);
        DrawLine(center + new Vector2(-r, r), center + new Vector2(r, -r), color, 3f);
    }

    // 段位：bit0=a 顶, 1=b 右上, 2=c 右下, 3=d 底, 4=e 左下, 5=f 左上, 6=g 中。
    private static int DigitMask(char c) => c switch
    {
        '0' => 0b0111111,
        '1' => 0b0000110,
        '2' => 0b1011011,
        '3' => 0b1001111,
        '4' => 0b1100110,
        '5' => 0b1101101,
        '6' => 0b1111101,
        '7' => 0b0000111,
        '8' => 0b1111111,
        '9' => 0b1101111,
        _ => 0,
    };

    private void DrawSevenSeg(Rect2 r, int mask, Color on)
    {
        var off = new Color(on.R, on.G, on.B, 0.08f);
        const float t = 6f, g = 1.6f, skew = 0.1f;
        var x0 = r.Position.X;
        var y0 = r.Position.Y;
        var x1 = r.End.X;
        var y1 = r.End.Y;
        var ym = (y0 + y1) / 2f;
        var segments = new[]
        {
            Horizontal(x0, x1, y0 + t / 2f),
            Vertical(x1 - t / 2f, y0, ym),
            Vertical(x1 - t / 2f, ym, y1),
            Horizontal(x0, x1, y1 - t / 2f),
            Vertical(x0 + t / 2f, ym, y1),
            Vertical(x0 + t / 2f, y0, ym),
            Horizontal(x0, x1, ym),
        };
        for (var i = 0; i < 7; i++)
        {
            var points = segments[i];
            for (var k = 0; k < points.Length; k++)
            {
                // 数码管常见的右斜。
                points[k].X += (ym - points[k].Y) * skew;
            }

            DrawColoredPolygon(points, (mask & (1 << i)) != 0 ? on : off);
        }

        Vector2[] Horizontal(float a, float b, float y) => new[]
        {
            new Vector2(a + g, y), new Vector2(a + g + t / 2f, y - t / 2f), new Vector2(b - g - t / 2f, y - t / 2f),
            new Vector2(b - g, y), new Vector2(b - g - t / 2f, y + t / 2f), new Vector2(a + g + t / 2f, y + t / 2f),
        };

        Vector2[] Vertical(float x, float a, float b) => new[]
        {
            new Vector2(x, a + g), new Vector2(x + t / 2f, a + g + t / 2f), new Vector2(x + t / 2f, b - g - t / 2f),
            new Vector2(x, b - g), new Vector2(x - t / 2f, b - g - t / 2f), new Vector2(x - t / 2f, a + g + t / 2f),
        };
    }

    // 观察窗旁边的小表盘，金属圈包着。
    private void DrawDial(Vector2 center, float radius)
    {
        const float start = Mathf.Pi * 1.1f, end = Mathf.Pi * 1.9f;
        DrawCircle(center, radius + 4f, Ink);
        DrawCircle(center, radius + 2.5f, Metal);
        DrawCircle(center, radius, new Color(0.05f, 0.055f, 0.065f));
        DrawArc(center, radius - 5f, start, Mathf.Lerp(start, end, 0.62f), 24, new Color(0.9f, 0.88f, 0.8f, 0.5f), 2f);
        DrawArc(center, radius - 5f, Mathf.Lerp(start, end, 0.62f), end, 12, new Color(1f, 0.25f, 0.15f, 0.85f), 3f);
        for (var i = 0; i <= 8; i++)
        {
            var a = Mathf.Lerp(start, end, i / 8f);
            var dir = Vector2.FromAngle(a);
            DrawLine(center + dir * (radius - 11f), center + dir * (radius - 5f), new Color(0.85f, 0.85f, 0.8f, 0.7f), i % 2 == 0 ? 2f : 1f);
        }

        var needle = Mathf.Lerp(start, end, _dial);
        if (_level == 3)
        {
            // 百倍时指针在红区里抖。
            needle += Mathf.Sin(_time * 37f) * 0.025f;
        }

        var tip = center + Vector2.FromAngle(needle) * (radius - 6f);
        DrawLine(center, tip, new Color(1f, 0.3f, 0.2f), 3f);
        DrawCircle(center, 4f, new Color(0.75f, 0.76f, 0.8f));
    }

    // 卡通白烟：先画一层偏蓝的灰影，再画白团，团和团连成一片云。
    private void DrawSmoke()
    {
        foreach (var pass in new[] { 0, 1, 2 })
        {
            foreach (var p in _puffs)
            {
                var t = p.Age / p.Life;
                var grow = 1f - Mathf.Pow(1f - Mathf.Min(1f, t * 2.2f), 3f);
                var radius = p.Radius * (0.35f + 0.85f * grow) * (1f - 0.25f * t);
                var alpha = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
                var at = p.From + p.Velocity * p.Age * (1f - 0.4f * t);
                switch (pass)
                {
                    case 0:
                        _smoke.DrawCircle(at + new Vector2(0f, radius * 0.14f), radius, new Color(0.7f, 0.73f, 0.82f, alpha));
                        break;
                    case 1:
                        _smoke.DrawCircle(at, radius * 0.9f, new Color(0.985f, 0.985f, 1f, alpha));
                        break;
                    default:
                        _smoke.DrawCircle(at + new Vector2(-radius * 0.28f, -radius * 0.3f), radius * 0.35f, new Color(1f, 1f, 1f, alpha * 0.9f));
                        break;
                }
            }
        }
    }
}
