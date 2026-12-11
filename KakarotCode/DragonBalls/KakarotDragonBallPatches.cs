using System.Reflection;
using Godot;
using HarmonyLib;
using KakarotMod.KakarotCode.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using KakarotMod.KakarotCode.Extensions;

namespace KakarotMod.KakarotCode.DragonBalls;

[HarmonyPatch]
public static class KakarotDragonBallNewRunPatch
{
    public static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer)),
        AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer)),
    ];

    public static void Postfix(RunState state)
    {
        foreach (var player in state.Players)
        {
            if (!player.IsKakarot())
            {
                continue;
            }

            var relic = ModelDb.Relic<KakarotSevenDragonBalls>().ToMutable();
            relic.FloorAddedToDeck = 1;
            player.AddRelicInternal(relic);
            SaveManager.Instance.MarkRelicAsSeen(relic);
        }
    }
}

[HarmonyPatch(typeof(NClickableControl), nameof(NClickableControl._GuiInput))]
public static class KakarotDragonBallClickPatch
{
    public static void Postfix(NClickableControl __instance, InputEvent inputEvent)
    {
        if (__instance is not NRelicInventoryHolder holder
            || inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }
            || holder.Relic?.Model is not KakarotSevenDragonBalls relic)
        {
            return;
        }

        TryActivate(relic);
    }

    internal static void TryActivate(KakarotSevenDragonBalls relic)
    {
        if (!LocalContext.IsMe(relic.Owner) || CombatManager.Instance.PlayerActionsDisabled
            || !relic.CanSummon || relic.RequestPending)
        {
            return;
        }

        relic.RequestPending = true;
        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new KakarotSummonShenronAction(relic.Owner));
    }
}

// 第一幕：等所有人的先古事件都结束、离开事件房后再选龙珠套组（参考海克斯符文的做法）。
[HarmonyPatch(typeof(NEventRoom), nameof(NEventRoom.Proceed))]
public static class KakarotDragonBallAncientProceedPatch
{
    public static void Postfix(ref Task __result)
    {
        var state = RunManager.Instance.DebugOnlyGetState();
        if (state is not { CurrentActIndex: 0, CurrentRoom: EventRoom { CanonicalEvent: AncientEventModel } }
            || !KakarotSevenDragonBalls.AnySetPending(state))
        {
            return;
        }

        __result = SelectAfter(__result, state);
    }

    private static async Task SelectAfter(Task original, RunState state)
    {
        await original;
        var reopenMap = false;
        try
        {
            await WaitForAllEventsFinished(state);
            if (RunManager.Instance.DebugOnlyGetState() != state || !KakarotSevenDragonBalls.AnySetPending(state))
            {
                return;
            }

            NMapScreen.Instance?.SetTravelEnabled(enabled: false);
            // 地图盖在选择界面上面，先收起地图，选完再打开（海克斯也是这么做的）。
            if (NMapScreen.Instance?.IsOpen == true)
            {
                NMapScreen.Instance.Close(animateOut: false);
                reopenMap = true;
                var tree = (SceneTree)Engine.GetMainLoop();
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }

            var relic = state.Players.Select(player => player.GetRelic<KakarotSevenDragonBalls>())
                .First(relic => relic != null)!;
            await relic.EnsureAllSetsSelected();
        }
        catch (Exception ex)
        {
            // 没选成也不能把原版流程带崩，开战前还会再弹一次
            Log.Error($"[Kakarot] Dragon Ball set selection after ancient failed: {ex}");
        }
        finally
        {
            if (RunManager.Instance.DebugOnlyGetState() == state && NMapScreen.Instance != null)
            {
                NMapScreen.Instance.SetTravelEnabled(enabled: true);
                if (reopenMap && !NMapScreen.Instance.IsOpen)
                {
                    NMapScreen.Instance.Open();
                }
            }
        }
    }

    private static async Task WaitForAllEventsFinished(RunState state)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        while (RunManager.Instance.DebugOnlyGetState() == state)
        {
            var events = RunManager.Instance.EventSynchronizer.Events.ToList();
            if (events.Count >= state.Players.Count && events.All(e => e.IsFinished))
            {
                return;
            }

            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }
}
