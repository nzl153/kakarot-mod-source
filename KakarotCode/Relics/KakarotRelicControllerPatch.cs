using Godot;
using HarmonyLib;
using KakarotMod.KakarotCode.Daima;
using KakarotMod.KakarotCode.DragonBalls;
using KakarotMod.KakarotCode.Gravity;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Relics;

namespace KakarotMod.KakarotCode.Relics;

[HarmonyPatch]
internal static class KakarotRelicControllerPatch
{
    private static bool HasActivation(RelicModel relic) =>
        relic is KakarotSevenDragonBalls or KakarotDaimaThirdEye or KakarotGravityWeights;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NInputManager), nameof(NInputManager._UnhandledInput))]
    private static bool HandleActivation(NInputManager __instance, InputEvent inputEvent,
        Dictionary<StringName, StringName> ____controllerInputMap)
    {
        if (__instance.ControllerManager.InputType != InputType.Controller
            || !____controllerInputMap.TryGetValue(MegaInput.confirm, out var binding)
            || (!inputEvent.IsActionPressed(binding) && !inputEvent.IsActionReleased(binding))
            || !NGame.IsGameFocusedWindow() || NGame.Instance.Transition.InTransition
            || __instance.GetViewport().GuiGetFocusOwner() is not NRelicInventoryHolder holder
            || holder.Relic?.Model is not { } relic || !HasActivation(relic))
        {
            return true;
        }

        // 原版会把同一次物理输入分别转为检视和结束回合。
        __instance.GetViewport().SetInputAsHandled();
        if (inputEvent.IsActionPressed(binding))
        {
            switch (relic)
            {
                case KakarotSevenDragonBalls balls:
                    KakarotDragonBallClickPatch.TryActivate(balls);
                    break;
                case KakarotDaimaThirdEye eye:
                    KakarotDaimaThirdEyeClickPatch.TryActivate(eye);
                    break;
                case KakarotGravityWeights weights:
                    KakarotGravityTrainingClickPatch.TryActivate(weights);
                    break;
            }
        }

        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NRelicInventoryHolder), nameof(NRelicInventoryHolder._Ready))]
    private static void AddActivationGlyph(NRelicInventoryHolder __instance)
    {
        if (!HasActivation(__instance.Relic.Model))
        {
            return;
        }

        var glyph = new TextureRect
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        __instance.AddChild(glyph);
        glyph.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        glyph.OffsetLeft = -11f;
        glyph.OffsetRight = 11f;
        glyph.OffsetTop = 0f;
        glyph.OffsetBottom = 22f;
        __instance.FocusEntered += () =>
        {
            if (NControllerManager.Instance?.InputType == InputType.Controller)
            {
                glyph.Texture = NInputManager.Instance.GetHotkeyIcon(MegaInput.confirm);
                glyph.Visible = glyph.Texture != null;
            }
        };
        __instance.FocusExited += () => glyph.Hide();
    }
}
