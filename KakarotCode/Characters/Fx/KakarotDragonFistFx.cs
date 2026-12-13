using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 立体龙拳：龙头和龙身是真 3D 网格，在透明子视口里渲染后叠回 2D 画面。
// 龙头沿一条盘旋的曲线飞，121 根骨骼按弧长跟在后面。
public sealed partial class KakarotDragonFistFx : Node2D
{
    public const float HitTime = 0.54f;

    private const string HeadPath = "res://Kakarot/Models/kakarot_dragon_head.res";
    private const string BodyPath = "res://Kakarot/Models/kakarot_dragon_body.scn";
    private const string InkShaderPath = "res://Kakarot/Shaders/kakarot_dragon_ki.gdshader";
    private const string EdgeShaderPath = "res://Kakarot/Shaders/kakarot_dragon_edge.gdshader";

    private const float Release = 0.071f;
    private const float EndTime = 1.04f;
    private const float BoneSpacing = 12f;

    private static Mesh _headMesh;
    private static PackedScene _bodyScene;
    private static ShaderMaterial _ink;
    private static ShaderMaterial _edge;

    private readonly Curve3D _path = new() { BakeInterval = 5f };
    private readonly Sprite2D _layer = new();
    private readonly Node2D _flash = new();
    private readonly MeshInstance3D _head = new();
    private Skeleton3D _spine;
    private MeshInstance3D _body;
    private Vector2 _contact;
    private Color _fire;
    private Color _light;
    private Action _onHit;
    private bool _jade;
    private bool _hitDone;
    private float _hitLength;
    private float _time;
    private float _distance;
    private float _trailEnd;

    // 全部是世界坐标。fist 是拳尖，impact 是龙头最终飞到的位置，contact 是咬中的目标。
    public static KakarotDragonFistFx Play(Node2D parent, Vector2 fist, Vector2 impact, Vector2 contact, bool jade, Action onHit)
    {
        Load();
        var fx = new KakarotDragonFistFx { Name = "KakarotDragonFistFx", ZIndex = 26, _jade = jade, _onHit = onHit };
        parent.AddChild(fx);
        fx.Begin(fist, impact, contact);
        return fx;
    }

    // 进战斗时先画两帧，把模型加载和着色器编译的卡顿提前消化掉。
    public static void WarmUp(Node2D parent)
    {
        var fx = Play(parent, Vector2.Zero, new Vector2(1070f, 0f), new Vector2(750f, 0f), false, null);
        fx._time = 0.4f;
        fx.Pose();
        fx.SetProcess(false);
        fx.ZIndex = -100;
        fx.Scale = new Vector2(0.002f, 0.002f);
        fx.GetTree().CreateTimer(0.2).Timeout += () =>
        {
            if (IsInstanceValid(fx))
            {
                fx.QueueFree();
            }
        };
    }

    private static void Load()
    {
        if (_ink != null)
        {
            return;
        }

        _headMesh = ResourceLoader.Load<Mesh>(HeadPath);
        _bodyScene = ResourceLoader.Load<PackedScene>(BodyPath);
        _edge = new ShaderMaterial { Shader = ResourceLoader.Load<Shader>(EdgeShaderPath) };
        _ink = new ShaderMaterial { Shader = ResourceLoader.Load<Shader>(InkShaderPath) };
    }

    private void Begin(Vector2 fist, Vector2 impact, Vector2 contact)
    {
        _fire = new Color(_jade ? "1bda88" : "ffa210");
        _light = new Color(_jade ? "b5ffdd" : "fff479");
        var delta = impact - fist;
        float dir = delta.X < 0f ? -1f : 1f;
        GlobalTransform = new Transform2D((delta * dir).Angle(), new Vector2(dir, 1f), 0f, fist);
        _contact = ToLocal(contact);
        BuildPath(delta.Length());
        BuildStage(delta.Length());
        Pose();
    }

    private void BuildPath(float length)
    {
        float d = _contact.X;
        float h = Mathf.Min(1f, d / 560f);
        var knots = new Vector3[]
        {
            Vector3.Zero,
            new(0.15f * d, 64f * h, -94f), new(0.33f * d, 12f * h, -157f),
            new(0.45f * d, -82f * h, -71f), new(0.37f * d, -123f * h, 42f),
            new(0.225f * d, -66f * h, 147f), new(0.25f * d, 53f * h, 214f),
            new(0.42f * d, 150f * h, 241f), new(0.61f * d, 110f * h, 190f),
            new(0.83f * d, 12f * h, 195f), new(d, -_contact.Y, 251f),
            new(d + Mathf.Min(160f, (length - d) * 0.5f), -_contact.Y * 0.7f, 224f),
            new(length, 0f, 130f),
        };
        for (int i = 0; i < knots.Length; i++)
        {
            var handle = (knots[Math.Min(i + 1, knots.Length - 1)] - knots[Math.Max(0, i - 1)]) / 6f;
            _path.AddPoint(knots[i], -handle, handle);
        }

        _hitLength = _path.GetClosestOffset(knots[^3]);
    }

    private void BuildStage(float length)
    {
        // 左边多留一截，近距离盘回来的身子不会被裁掉。
        const float left = 220f;
        var screen = GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect();
        float right = Mathf.Min(length + 160f, screen.End.X + 12f);
        var view = new SubViewport
        {
            World3D = new World3D(),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            Size = new Vector2I(Mathf.CeilToInt(Mathf.Max(right, 400f) + left), 600),
        };
        AddChild(view);
        var camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Position = new Vector3(view.Size.X * 0.5f - left, 24f, 900f),
            Size = view.Size.Y,
        };
        view.AddChild(camera);

        _spine = _bodyScene.Instantiate<Skeleton3D>();
        _body = _spine.GetChild<MeshInstance3D>(0);
        _body.MaterialOverride = _ink;
        _body.CustomAabb = new Aabb(new Vector3(-left, -340f, -360f), new Vector3(view.Size.X, 720f, 780f));
        view.AddChild(_spine);
        _head.Mesh = _headMesh;
        _head.MaterialOverride = _ink;
        view.AddChild(_head);

        _layer.Texture = view.GetTexture();
        _layer.Modulate = new Color(_jade ? "24ef99" : "ff9919");
        _layer.Material = _edge;
        _layer.Position = new Vector2(camera.Position.X, -camera.Position.Y);
        AddChild(_layer);
        AddChild(_flash);
        _flash.Draw += DrawFlash;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (!_hitDone && _time >= HitTime)
        {
            _hitDone = true;
            _onHit?.Invoke();
        }

        if (_time >= EndTime)
        {
            QueueFree();
            return;
        }

        Pose();
        QueueRedraw();
        _flash.QueueRedraw();
    }

    private static float Step(float from, float to, float x) => Mathf.SmoothStep(from, to, x);

    private void Pose()
    {
        // 蓄气那几帧先让子视口画好，再露出来。
        _layer.Visible = _time >= Release;
        float rush = Mathf.Clamp((_time - Release) / (HitTime - Release), 0f, 1f);
        float follow = Step(0.59f, 0.895f, _time);
        _distance = Mathf.Lerp(_hitLength * Mathf.Pow(rush, 1.1f), _path.GetBakedLength(), follow);
        var p = _path.SampleBaked(_distance);
        float emerge = Step(Release, 0.196f, _time);
        float yaw = 0.37f + 1.10f * Step(0.18f, 0.304f, _time) - 1.22f * Step(0.304f, 0.466f, _time) - 0.34f * follow;
        float pitch = 0.39f - 0.67f * Step(0.117f, 0.224f, _time) + 0.73f * Step(0.26f, 0.39f, _time)
            - 0.49f * Step(0.39f, 0.475f, _time) + 0.20f * Step(0.48f, 0.555f, _time);
        var turn = new Basis(Vector3.Back, pitch) * new Basis(Vector3.Up, -yaw);
        turn = turn.Rotated(turn.X, -0.25f * Mathf.Sin(rush * Mathf.Tau));
        float size = Mathf.Max((0.89f + p.Z * 0.00061f) * emerge, 0.001f);
        // 正脸朝镜头时把头往前提，免得埋进盘起来的身子里。
        p.Z += 148f * emerge + 82f * Step(0.7f, 1.47f, yaw);
        _head.Transform = new Transform3D(turn.Scaled(Vector3.One * size), p);

        float gape = 0.11f + 0.68f * Step(0.16f, 0.4f, _time) - 0.58f * Step(0.515f, 0.576f, _time) + 0.27f * follow;
        float burn = Mathf.Lerp(1800f, -175f, Step(0.555f, 1.035f, _time));
        _trailEnd = Mathf.Max(0f, _distance - Mathf.Clamp(burn, 0f, 1420f) * (0.89f - 0.19f * follow));
        var action = new Vector4(_time, gape, _jade ? 1f : 0f, burn);
        _head.SetInstanceShaderParameter("action", action);
        _body.SetInstanceShaderParameter("action", action);
        _layer.Modulate = _layer.Modulate with { A = 1f - Step(0.96f, EndTime, _time) };
        BendBody(emerge, follow, burn);
    }

    private void BendBody(float emerge, float follow, float burn)
    {
        int bones = _spine.GetBoneCount();
        for (int i = 0; i < bones; i++)
        {
            float back = i * BoneSpacing;
            float s = _distance - back * (0.89f - 0.19f * follow);
            var p = _path.SampleBaked(Mathf.Max(0f, s));
            p.Z += 116f * emerge * (1f - Step(0f, 135f, back));
            var tangent = (_path.SampleBaked(Mathf.Max(0f, s) + 6f) - _path.SampleBaked(Mathf.Max(0f, s - 6f))).Normalized();
            var up = Vector3.Back.Cross(tangent).Normalized();
            var basis = new Basis(tangent, up, tangent.Cross(up)).Rotated(tangent, -0.12f + 0.32f * Mathf.Sin(s * 0.007f + _time * 6f));
            float r = (0.77f + 0.0007f * p.Z) * emerge * Step(-12f, 95f, s) * Step(-60f, 150f, burn - back);
            r *= 0.63f + 0.37f * Step(0f, 92f, back);
            _spine.SetBonePose(i, new Transform3D(basis.Scaled(Vector3.One * Mathf.Max(r, 0.001f)), p));
        }
    }

    // 两头收尖的笔触，自己交叉也不会出错。
    private static void Stroke(Node2D target, Vector2[] line, float width, Color color)
    {
        int last = line.Length - 1;
        var verts = new Vector2[line.Length * 2];
        var indices = new List<int>(last * 6);
        for (int i = 0; i <= last; i++)
        {
            var tangent = line[Math.Min(i + 1, last)] - line[Math.Max(i - 1, 0)];
            var n = tangent.Orthogonal().Normalized() * width * Mathf.Sin(Mathf.Pi * i / last);
            verts[2 * i] = line[i] - n;
            verts[2 * i + 1] = line[i] + n;
            if (i > 0)
            {
                int k = 2 * i;
                indices.AddRange(new[] { k - 2, k - 1, k, k, k - 1, k + 1 });
            }
        }

        RenderingServer.CanvasItemAddTriangleArray(target.GetCanvasItem(), indices.ToArray(), verts, new[] { color });
    }

    private static void Arc(Node2D target, Vector2 center, Vector2 radius, float tilt, float start, float width, Color color)
    {
        var points = Enumerable.Range(0, 25)
            .Select(i => center + (radius * Vector2.FromAngle(start + i * 0.115f)).Rotated(tilt))
            .ToArray();
        Stroke(target, points, width, color);
    }

    public override void _Draw()
    {
        if (_time < 0.202f)
        {
            DrawCharge();
        }

        if (_time is > 0.12f and < 0.98f)
        {
            DrawWake();
        }

        float t = (_time - HitTime) / 0.285f;
        if (t is >= 0f and < 1f)
        {
            DrawBurst(t);
        }
    }

    private void DrawCharge()
    {
        float radius = 10f + Mathf.Abs(_time - Release) * 700f;
        float a = (0.24f + 0.76f * Step(0f, 0.05f, _time)) * (1f - Step(0.096f, 0.202f, _time));
        for (int j = 0; j < 3; j++)
        {
            float r = radius * (1f + j * 0.24f);
            Arc(this, Vector2.Zero, new Vector2(0.54f, 1f) * r, 0.28f - j * 0.21f, _time * 31f + j * 2.1f, 3f * a, new Color(_light, a));
            var axis = Vector2.FromAngle(j * 1.07f - _time * 7f) * (28f + 38f * j) * a;
            var spark = new[] { -axis, Vector2.Zero, axis * 0.6f };
            Stroke(this, spark, 6f * a, new Color(_fire, a));
            Stroke(this, spark, 2f * a, new Color(_light, a));
        }

        DrawCircle(Vector2.Zero, 22f * a, new Color(_light, a * 0.55f));
        DrawCircle(Vector2.Zero, 14f * a, new Color(Colors.White, a));
    }

    private void DrawBurst(float t)
    {
        float u = 1f - Mathf.Pow(1f - t, 3f);
        float radius = 86f + 139f * u;
        // 碎片在 t 接近 1 时收成一条线，再画多边形会三角化失败。
        for (int i = 0; i < 13 && t < 0.94f; i++)
        {
            var axis = Vector2.FromAngle(0.36f + i * Mathf.Tau / 13f + 0.18f * Mathf.Sin(i * 7f));
            float reach = (1f + 0.34f * Mathf.Sin(14f * i)) * radius;
            var p = _contact + new Vector2(42f * u, 0f);
            var tail = p + axis * reach * t;
            var mid = p + axis * reach * (0.23f + 0.77f * t);
            var tip = p + axis * reach;
            var n = axis.Orthogonal() * (1f - t) * (28f + 13f * Mathf.Cos(i));
            DrawColoredPolygon(new[] { tail, mid + n, tip, mid - n }, new Color(_fire, 1f - t));
            DrawColoredPolygon(new[] { tail, mid + n * 0.57f, tip, mid - n * 0.57f }, new Color(_light, 1f - t * t));
        }

        for (int j = 0; j < 2; j++)
        {
            Arc(this, _contact, new Vector2(0.42f, 1f) * radius * (1f + j * 0.24f), 0.32f, Mathf.Pi * j + u * 2.2f, 8f * (1f - t), new Color(_light, 1f - u));
        }
    }

    private void DrawWake()
    {
        float start = Mathf.Max(0f, _trailEnd - 240f);
        float visibility = Step(0.12f, 0.25f, _time) * (1f - Step(0.80f, 0.98f, _time));
        for (int j = 0; j < 6; j++)
        {
            float age = Mathf.PosMod(_time * 1.93f + 0.19f * j, 1f);
            float end = _distance - (_distance - start) * age * 0.69f;
            float begin = Mathf.Max(start, end - 420f - 90f * Mathf.Sin(j));
            float side = j % 2 == 1 ? -1f : 1f;
            var line = new Vector2[32];
            for (int i = 0; i < 32; i++)
            {
                float s = Mathf.Lerp(begin, end, i / 31f);
                var p = _path.SampleBaked(s);
                var tangent = _path.SampleBaked(s + 32f) - _path.SampleBaked(Mathf.Max(s - 32f, 0f));
                var n = new Vector2(tangent.Y, tangent.X) / Mathf.Max(50f, tangent.Length());
                float u = s / _hitLength;
                float w = (64f + 0.098f * p.Z + 19f * Mathf.Sin(0.016f * s - _time * 15f + j)) * Step(0f, 110f, s);
                w *= 0.82f + side * 0.18f * (2f * Step(0.55f, 0.74f, u) - 1f);
                // 盘得最紧的那段改成绕圆心走，内侧不会打折。
                float loop = Step(0.23f, 0.41f, u) * (1f - Step(0.68f, 0.85f, u));
                var point = new Vector2(p.X, -p.Y);
                var radial = (new Vector2(_contact.X * 0.36f, 0f) - point) * 0.009f;
                line[i] = point + n.Lerp(radial, loop) * w * side;
            }

            for (int i = 2; i < line.Length - 2; i++)
            {
                line[i] = (line[i - 2] + line[i] * 2f + line[i + 2]) * 0.25f;
            }

            float opacity = Mathf.Sin(Mathf.Pi * age) * visibility;
            Stroke(this, line, 3.5f, new Color(_fire, 0.55f * opacity));
            Stroke(this, line, 1.4f, new Color(_light, opacity));
        }
    }

    // 画在龙上面的一层：咬中的白光和尾巴烧尽时飘走的气丝。
    private void DrawFlash()
    {
        float t = (_time - HitTime) / 0.23f;
        if (t is >= 0f and < 1f)
        {
            float k = 1f - Mathf.Pow(1f - t, 3f);
            var r = new Vector2(0.44f, 1f) * (60f + 152f * k);
            Arc(_flash, _contact, r, 0.32f, 1.65f, 7f * (1f - t), new Color(_light, 1f - t));
            Arc(_flash, _contact, r, 0.32f, 1.65f, 2f * (1f - t), new Color(Colors.White, 1f - t));
            for (int j = 0; j < 3; j++)
            {
                var d = Vector2.FromAngle(j switch { 0 => -1.24f, 1 => 0.04f, _ => 0.7f });
                var center = _contact + d * 105f * k;
                var half = d * (89f + (224f - j * 48f) * k);
                float width = (12f - j * 3f) * (1f - t) * (1f - t);
                var ray = new[] { center - half, center, center + half };
                Stroke(_flash, ray, width, new Color(_light, 1f - t));
                Stroke(_flash, ray, width * 0.5f, new Color(Colors.White, 1f - t));
            }
        }

        var tail = _path.SampleBaked(_trailEnd);
        for (int i = 0; i < 11; i++)
        {
            float a = (_time - 0.65f - i * 0.021f) / 0.165f;
            if (a is <= 0f or >= 1f)
            {
                continue;
            }

            var pos = new Vector2(tail.X - 170f * a, -tail.Y + Mathf.Sin(4f * i) * 77f * a);
            var line = new Vector2[12];
            for (int j = 0; j < 12; j++)
            {
                line[j] = pos + new Vector2(j * 12f, 17f * Mathf.Sin(0.4f * j + i + 7f * a));
            }

            Stroke(_flash, line, 4f * Mathf.Sin(a * Mathf.Pi), new Color(_light, 1f - a));
        }
    }
}
