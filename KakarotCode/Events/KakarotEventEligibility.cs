using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using KakarotMod.KakarotCode.Extensions;

namespace KakarotMod.KakarotCode.Events;

internal static class KakarotEventEligibility
{
    /// <summary>
    /// 玩家在设置里勾了「关闭弗利萨挑战以外的本 mod 事件」时直接不进池子；联机以房主设置为准（见 KakarotEventSettingSync）。
    /// 弗利萨挑战不经过这里（IsAllowed 恒 false），故不受影响。
    /// </summary>
    internal static bool AllowsExtraEvent(IRunState runState) =>
        !KakarotEventSettingSync.ExtraEventsDisabled(runState) && HasKakarot(runState);

    internal static bool HasKakarot(IRunState runState)
    {
        return runState.Players.Any(player => player.IsKakarot());
    }
}
