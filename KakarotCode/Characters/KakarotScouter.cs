using System.Linq;
using Godot;
using HarmonyLib;
using KakarotMod.KakarotCode.Characters.Fx;
using KakarotMod.KakarotCode.Config;
using KakarotMod.KakarotCode.Encounters;
using KakarotMod.KakarotCode.Helpers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;

namespace KakarotMod.KakarotCode.Characters;

// 战斗力探测器彩蛋：本机玩家是卡卡罗特时，精英和 Boss 战开场扫一下最强的敌人，Boss 会爆表。
// 只在本机播，不碰任何战斗状态。触发条件都在 ShouldScan 里，以后要改触发方式只动这一处。
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.SetUpCombat))]
public static class KakarotScouter
{
    private const float DelaySeconds = 0.7f;
    private static bool _subscribed;

    private static void Postfix()
    {
        if (_subscribed)
        {
            return;
        }

        _subscribed = true;
        CombatManager.Instance.CombatBegan += OnCombatBegan;
    }

    private static bool ShouldScan(CombatState state, out CombatRoom room)
    {
        room = state.RunState.CurrentRoom as CombatRoom;
        return room != null
            && !KakarotModConfig.DisableScouter
            && room.RoomType is RoomType.Elite or RoomType.Boss
            && state.Players.Any(p => LocalContext.IsMe(p) && p.Character is Kakarot);
    }

    private static void OnCombatBegan(CombatState state)
    {
        // 弗利萨登场台词：谁打都播，跟探测器读数一起开始。
        if (!KakarotModConfig.DisableEnemyLines && state.RunState.CurrentRoom is CombatRoom { Encounter: FriezaBossEncounter } && Engine.GetMainLoop() is SceneTree t)
        {
            t.CreateTimer(DelaySeconds).Timeout += () =>
            {
                KakarotAudio.PlaySfx("voice/voice_frieza_power_level.ogg");
                KakarotLineCaption.Show(
                    new LocString("gameplay_ui", "KAKAROTMOD-FRIEZA_INTRO_NAME").GetRawText(),
                    new LocString("gameplay_ui", "KAKAROTMOD-FRIEZA_INTRO_LINE").GetRawText(),
                    new Color(0.85f, 0.62f, 1f), 3.6f, LocManager.Instance?.Language ?? "eng");
            };
        }

        if (!ShouldScan(state, out var room) || Engine.GetMainLoop() is not SceneTree tree)
        {
            return;
        }

        var target = state.Enemies.Where(e => e.IsAlive).OrderByDescending(e => e.MaxHp).FirstOrDefault();
        if (target == null)
        {
            return;
        }

        // 弗利萨那句「我的战斗力是 53 万」。
        var frieza = room.Encounter is FriezaBossEncounter;
        var power = frieza ? 530000L : target.MaxHp * 37L;
        var overflow = frieza || room.RoomType == RoomType.Boss;
        tree.CreateTimer(DelaySeconds).Timeout += () =>
        {
            var node = NCombatRoom.Instance?.GetCreatureNode(target);
            var visuals = node?.Visuals;
            if (visuals == null || !GodotObject.IsInstanceValid(visuals) || !target.IsAlive)
            {
                return;
            }

            var model = visuals.GetNodeOrNull<Sprite2D>("StaticModel");
            Vector2 center, size;
            if (model?.Texture != null)
            {
                var rect = model.GetRect();
                center = model.ToGlobal(rect.GetCenter());
                size = rect.Size * model.GlobalScale.Abs();
            }
            else
            {
                size = new Vector2(220f, 300f);
                center = visuals.GlobalPosition - new Vector2(0f, size.Y / 2f);
            }

            var label = new LocString("gameplay_ui", "KAKAROTMOD-SCOUTER_POWER_LEVEL").GetFormattedText();
            KakarotScouterFx.Show(visuals, center, size, label, power, overflow, FindUiFont());
        };
    }

    // 拿战斗界面上一个现成文字控件的字体，跟着游戏语言走。
    internal static Font FindUiFont()
    {
        var root = (Engine.GetMainLoop() as SceneTree)?.Root;
        var label = root?.FindChildren("*", "RichTextLabel", true, false).OfType<RichTextLabel>().FirstOrDefault();
        return label?.GetThemeFont("normal_font");
    }
}
