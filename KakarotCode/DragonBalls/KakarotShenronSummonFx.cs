#nullable enable
using Godot;
using KakarotMod.KakarotCode.Helpers;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace KakarotMod.KakarotCode.DragonBalls;

// 召唤神龙的全屏演出：一张盖住战斗房间的全屏矩形，画面在 Kakarot/Fx/shenron_* 的脚本里。
// 纯表现，不碰玩法状态；挂在战斗房间下面，所以愿望菜单（在全局界面层）会盖在它上面。
internal sealed partial class KakarotShenronSummonFx : ColorRect
{
    private const string AudioDir = "sfx/shenron/";
    private static readonly Vector2 Stage = new(1920f, 1080f);

    // 留住脚本，它预载的模型就不会被卸掉重读。
    private static readonly Dictionary<KakarotDragonBallSet, GDScript> Scripts = new();

    private ColorRect _dragon = null!;
    private Tween? _cues;
    private string _voice = "";
    private bool _voicePlayed;
    private readonly TaskCompletionSource _introDone = new();

    public Task IntroDone => _introDone.Task;

    // 集齐后开战时先在角落里画一下，召唤那一刻不卡。
    public static void WarmUp(KakarotDragonBallSet set)
    {
        if (Scripts.ContainsKey(set) || NCombatRoom.Instance is not { } room)
        {
            return;
        }

        // 从开战钩子里调，画面出错不能拦住战斗。
        try
        {
            LoadScript(set).Call("warm_up", room);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Shenron warm-up failed: {ex}");
        }
    }

    private static string FxName(KakarotDragonBallSet set) => set switch
    {
        KakarotDragonBallSet.Namek => "namek",
        KakarotDragonBallSet.Super => "super",
        KakarotDragonBallSet.BlackStar => "blackstar",
        _ => "earth",
    };

    private static GDScript LoadScript(KakarotDragonBallSet set)
    {
        if (!Scripts.TryGetValue(set, out var script))
        {
            script = GD.Load<GDScript>($"res://Kakarot/Fx/shenron_{FxName(set)}/summon.gd");
            Scripts[set] = script;
        }

        return script;
    }

    private void Initialize(NCombatRoom room, KakarotDragonBallSet set, Creature summoner)
    {
        Name = "KakarotShenronSummonFx";
        Color = Colors.Transparent;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsPreset(LayoutPreset.FullRect);
        room.AddChild(this);

        _dragon = (ColorRect)LoadScript(set).New();
        _dragon.MouseFilter = MouseFilterEnum.Ignore;
        _dragon.Size = Stage;

        // 画面按 1920×1080 编排，别的屏幕比例等比放大铺满。
        float scale = Math.Max(room.Size.X / Stage.X, room.Size.Y / Stage.Y);
        _dragon.Scale = new Vector2(scale, scale);
        _dragon.Position = (room.Size - Stage * scale) * 0.5f;
        AddChild(_dragon);

        var head = new Vector2(560f, 510f);
        float dir = 1f;
        if (room.GetCreatureNode(summoner)?.Visuals is { } visuals && visuals.GetNodeOrNull<Sprite2D>("StaticModel") is { } model)
        {
            head = (model.GlobalPosition + new Vector2(0f, -110f * visuals.GlobalScale.Y) - _dragon.GlobalPosition) / scale;
            dir = model.FlipH ? -1f : 1f;
        }

        _dragon.Connect("intro_done", Callable.From(CompleteIntro));
        _dragon.TreeExited += QueueFree;
        _dragon.Call("play", head, dir);

        _voice = $"voice_{FxName(set)}.ogg";
        _cues = CreateTween().SetParallel();
        switch (set)
        {
            case KakarotDragonBallSet.Namek:
                Cue(1.06, "sfx_shenron_appear.ogg");
                Cue(1.82, "sfx_thunder.ogg");
                Cue(2.34, "sfx_thunder.ogg", -5f);
                CueVoice(3.1);
                break;
            case KakarotDragonBallSet.Super:
                Cue(1.0, "sfx_shenron_appear.ogg");
                CueVoice(3.4);
                break;
            case KakarotDragonBallSet.BlackStar:
                Cue(0.56, "sfx_thunder.ogg", -4f);
                Cue(1.1, "sfx_shenron_appear.ogg");
                Cue(2.44, "sfx_thunder.ogg");
                CueVoice(2.7);
                break;
            default:
                KakarotAudio.PlaySfx(AudioDir + "sfx_rain.ogg", -6f);
                Cue(1.12, "sfx_shenron_appear.ogg");
                Cue(2.05, "sfx_thunder.ogg");
                CueVoice(3.3);
                break;
        }
    }

    private void Cue(double at, string file, float volumeDb = 0f)
    {
        _cues!.TweenCallback(Callable.From(() => KakarotAudio.PlaySfx(AudioDir + file, volumeDb))).SetDelay(at);
    }

    private void CueVoice(double at)
    {
        _cues!.TweenCallback(Callable.From(PlayVoice)).SetDelay(at);
    }

    private void PlayVoice()
    {
        if (!_voicePlayed)
        {
            _voicePlayed = true;
            KakarotAudio.PlayVoice(AudioDir + _voice);
        }
    }

    public static KakarotShenronSummonFx? Start(KakarotDragonBallSet set, Creature summoner)
    {
        var room = NCombatRoom.Instance;
        if (room == null)
        {
            return null;
        }

        var fx = new KakarotShenronSummonFx();
        try
        {
            fx.Initialize(room, set, summoner);
            return fx;
        }
        catch (Exception ex)
        {
            // 没有画面也要让愿望菜单打开。
            GD.PrintErr($"[Kakarot][Vfx] Shenron summon failed: {ex}");
            fx.QueueFree();
            return null;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true } && !_introDone.Task.IsCompleted)
        {
            SkipIntro();
        }
    }

    public override void _Input(InputEvent input)
    {
        if (input.IsActionPressed(MegaInput.select)
            && NControllerManager.Instance?.InputType == InputType.Controller
            && ActiveScreenContext.Instance.IsCurrent((NCombatRoom)GetParent()))
        {
            GetViewport().SetInputAsHandled();
            SkipIntro();
        }
    }

    private void SkipIntro()
    {
        _cues?.Kill();
        PlayVoice();
        _dragon.Call("skip");
    }

    private void CompleteIntro()
    {
        SetProcessInput(false);
        _introDone.TrySetResult();
    }

    public void Finish()
    {
        if (!IsInstanceValid(this))
        {
            return;
        }

        CompleteIntro();
        MouseFilter = MouseFilterEnum.Ignore;
        KakarotAudio.PlaySfx(AudioDir + "sfx_shenron_fade.ogg");
        _cues?.Kill();
        _dragon.Call("finish");
    }
}
