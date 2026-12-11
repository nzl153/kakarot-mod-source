using System.Reflection;
using BaseLib.Config;
using Godot;
using HarmonyLib;
using KakarotMod.Kakarot.Scenes.CharSelect;
using KakarotMod.KakarotCode.Characters.Fx;
using KakarotMod.KakarotCode.Config;
using KakarotMod.KakarotCode.Extensions;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using KakarotCharacter = KakarotMod.KakarotCode.Characters.Kakarot;
using MainFile = KakarotMod.Kakarot.MainFile;

namespace KakarotMod.KakarotCode.Gravity;

// 选人界面右上角的重力修行面板，外观是 KakarotGravityConsole（重力室控制台）；
// 左右箭头复制自官方进阶条，复制出来的节点先改成左上角锚点再摆放。
[HarmonyPatch]
public static class KakarotGravityCharacterSelectPatch
{
    private const string PanelName = "KakarotGravityPanel";
    private const string ArrowKey = "kakarot_gravity_arrow";
    private const string UnavailableKey = "kakarot_gravity_panel_unavailable";
    private const string BgHomeKey = "kakarot_gravity_bg_home";
    private const string LockedColor = "#948c78";

    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen._Ready));
        yield return AccessTools.Method(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.SelectCharacter));
        yield return AccessTools.Method(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.OnSubmenuOpened));
        yield return AccessTools.Method(typeof(NCharacterSelectScreen), "AfterInitialized");
    }

    private static NCharacterSelectScreen _screen;

    [HarmonyPriority(Priority.Last)]
    public static void Postfix(NCharacterSelectScreen __instance)
    {
        _screen = __instance;
        if (__instance.HasMeta(UnavailableKey))
        {
            return;
        }

        var panel = __instance.GetNodeOrNull<Control>(PanelName) ?? CreatePanel(__instance);
        if (panel == null)
        {
            MainFile.Logger.Warn("Gravity panel: ascension panel nodes or mod config unavailable; panel disabled.");
            __instance.SetMeta(UnavailableKey, true);
            return;
        }

        panel.Visible = __instance.Lobby?.NetService.Type == NetGameType.Singleplayer
            && __instance.Lobby.LocalPlayer.character is KakarotCharacter;
        if (panel.Visible)
        {
            BindArrowFocus(__instance, panel.GetNode<KakarotGravityConsole>("KakarotGravityConsole"));
            Refresh(panel, false);
        }
    }

    // BaseLib 的自定义选人入口不走 SelectCharacter，直接改大厅角色，所以在这里也刷新一次。
    [HarmonyPatch(typeof(StartRunLobby), nameof(StartRunLobby.SetLocalCharacter))]
    private static class LobbyCharacterChangedPatch
    {
        private static void Postfix(StartRunLobby __instance)
        {
            if (_screen != null && GodotObject.IsInstanceValid(_screen) && _screen.Lobby == __instance)
            {
                KakarotGravityCharacterSelectPatch.Postfix(_screen);
            }
        }
    }

    private static Control CreatePanel(NCharacterSelectScreen screen)
    {
        var ascension = screen.GetNodeOrNull<Control>("%AscensionPanel");
        var text = ascension?.GetNodeOrNull<RichTextLabel>("HBoxContainer/AscensionDescription/Description");
        var leftArrow = ascension?.GetNodeOrNull<Control>("HBoxContainer/LeftArrowContainer");
        var rightArrow = ascension?.GetNodeOrNull<Control>("HBoxContainer/RightArrowContainer");
        var config = ModConfigRegistry.Get<KakarotModConfig>();
        if (text == null || leftArrow == null || rightArrow == null || config == null)
        {
            return null;
        }

        var panel = new Control
        {
            Name = PanelName,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 1f,
            AnchorRight = 1f,
            OffsetLeft = -KakarotGravityConsole.PanelWidth - 36f,
            OffsetRight = -36f,
            OffsetTop = 150f,
            OffsetBottom = 150f,
        };

        // 字体从官方进阶说明上拿，跟着游戏语言走。
        var console = KakarotGravityConsole.Create(text.GetThemeFont("normal_font"), text.GetThemeFont("bold_font"));
        console.LevelChanged += (_, to) => ShakeBackground(screen, to);
        panel.AddChild(console);
        console.LeftSlot.AddChild(CreateArrow(leftArrow, "LeftArrow", -1, panel, config));
        console.RightSlot.AddChild(CreateArrow(rightArrow, "RightArrow", 1, panel, config));

        screen.AddChild(panel);
        return panel;
    }

    private static Control CreateArrow(Control source, string buttonName, int step, Control panel, ModConfig config)
    {
        var arrow = (Control)source.Duplicate();
        arrow.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        arrow.Position = Vector2.Zero;
        arrow.Size = new Vector2(64, 64);
        // 官方左右箭头各用一份 local_to_scene 材质，复制节点后要单独拷一份，否则悬停高亮会串到进阶条上。
        var image = arrow.GetNode<TextureRect>($"{buttonName}/TextureRect");
        image.Material = (Material)image.Material.Duplicate();
        var button = arrow.GetNode<NButton>(buttonName);
        button.Visible = true;
        button.FocusMode = Control.FocusModeEnum.All;
        button.SetMeta(ArrowKey, true);
        button.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ =>
        {
            KakarotModConfig.GravityTraining = (KakarotGravityLevel)(((int)KakarotModConfig.GravityTraining + step + 4) % 4);
            config.Save();
            Refresh(panel, true);
        }));
        return arrow;
    }

    private static void BindArrowFocus(NCharacterSelectScreen screen, KakarotGravityConsole console)
    {
        var character = screen.GetNode("CharSelectButtons/ButtonContainer").GetChildren()
            .OfType<NCharacterSelectButton>().FirstOrDefault(button => button.Character is KakarotCharacter);
        if (character == null)
        {
            return;
        }

        var left = console.LeftSlot.GetChild<Control>(0).GetNode<NButton>("LeftArrow");
        var right = console.RightSlot.GetChild<Control>(0).GetNode<NButton>("RightArrow");
        character.FocusNeighborBottom = left.GetPath();
        left.FocusNeighborTop = right.FocusNeighborTop = character.GetPath();
        left.FocusNeighborBottom = left.GetPath();
        right.FocusNeighborBottom = right.GetPath();
        left.FocusNeighborLeft = left.FocusNeighborRight = right.GetPath();
        right.FocusNeighborLeft = right.FocusNeighborRight = left.GetPath();
    }

    [HarmonyPatch(typeof(NClickableControl), nameof(NClickableControl._GuiInput))]
    private static class ArrowInputPatch
    {
        private static void Postfix(NClickableControl __instance, InputEvent inputEvent)
        {
            if ((inputEvent.IsActionPressed(MegaInput.select) || inputEvent.IsActionReleased(MegaInput.select))
                && __instance.HasMeta(ArrowKey) && __instance.HasFocus())
            {
                __instance.AcceptEvent();
            }
        }
    }

    // 加重档位时选人背景跟着往下一沉、抖两下。
    private static void ShakeBackground(NCharacterSelectScreen screen, int level)
    {
        if (level == 0)
        {
            return;
        }

        foreach (var node in screen.FindChildren("*", "Control", true, false))
        {
            if (node is not KakarotCharSelectBg bg)
            {
                continue;
            }

            if (!bg.HasMeta(BgHomeKey))
            {
                bg.SetMeta(BgHomeKey, bg.Position);
            }

            var home = bg.GetMeta(BgHomeKey).AsVector2();
            var depth = 2f + level * 2f;
            var tw = bg.CreateTween();
            tw.TweenProperty(bg, "position", home + new Vector2(0f, depth), 0.05f);
            tw.TweenProperty(bg, "position", home + new Vector2(-depth * 0.4f, depth * 0.3f), 0.05f);
            tw.TweenProperty(bg, "position", home + new Vector2(depth * 0.3f, 0f), 0.06f);
            tw.TweenProperty(bg, "position", home, 0.12f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            return;
        }
    }

    private static string Text(string key) => new LocString("settings_ui", $"KAKAROTMOD-GRAVITY_PANEL.{key}").GetFormattedText();

    private static string TierName(KakarotGravityLevel level) =>
        new LocString("settings_ui", $"KAKAROTMOD-GRAVITY_TRAINING.{level}").GetFormattedText();

    private static void Refresh(Control panel, bool animate)
    {
        var level = KakarotModConfig.GravityTraining;
        var title = $"[gold]{Text("title")}[/gold]  ·  [b]{TierName(level)}[/b]";

        string bodyText;
        if (level == KakarotGravityLevel.Off)
        {
            bodyText = Text("off");
        }
        else
        {
            var enemy = new LocString("settings_ui", "KAKAROTMOD-GRAVITY_PANEL.enemy");
            enemy.Add("HpBoost", level switch { KakarotGravityLevel.TenTimes => 25, KakarotGravityLevel.FiftyTimes => 50, _ => 80 });
            enemy.Add("DamageBoost", level switch { KakarotGravityLevel.TenTimes => 10, KakarotGravityLevel.FiftyTimes => 20, _ => 30 });

            var lines = new List<string> { enemy.GetFormattedText() };
            for (var tier = KakarotGravityLevel.TenTimes; tier <= KakarotGravityLevel.HundredTimes; tier++)
            {
                var reward = Text($"reward{(int)tier}");
                if (level >= tier)
                {
                    lines.Add($"· {reward}");
                }
                else
                {
                    var locked = new LocString("settings_ui", "KAKAROTMOD-GRAVITY_PANEL.locked");
                    locked.Add("Tier", TierName(tier));
                    reward = reward.Replace("[gold]", "").Replace("[/gold]", "");
                    lines.Add($"[color={LockedColor}]· {reward}{locked.GetFormattedText()}[/color]");
                }
            }

            lines.Add(Text(level >= KakarotGravityLevel.FiftyTimes ? "weights" : "weightsNoCost"));
            lines.Add($"[color={LockedColor}]{Text("note")}[/color]");
            bodyText = string.Join("\n", lines);
        }

        panel.GetNode<KakarotGravityConsole>("KakarotGravityConsole").SetLevel((int)level, title, bodyText, animate);
    }
}
