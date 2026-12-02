#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using KakarotMod.KakarotCode.Encounters;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace KakarotMod.KakarotCode.Events;

public sealed class FriezaChallenge : CustomEventModel
{
    public override string CustomInitialPortraitPath =>
        "res://images/events/kakarotmod-frieza_challenge.png";

    public override bool IsShared => true;

    public override bool IsAllowed(MegaCrit.Sts2.Core.Runs.IRunState runState)
    {
        // This challenge is injected after the final act and must never enter a normal event pool.
        return false;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            new EventOption(this, AcceptChallenge, $"{Id.Entry}.pages.INITIAL.options.ACCEPT"),
            new EventOption(this, DeclineChallenge, $"{Id.Entry}.pages.INITIAL.options.DECLINE"),
        ];
    }

    public override Task Resume(AbstractRoom room)
    {
        MarkVisited();
        SetEventState(
            L10NLookup($"{Id.Entry}.pages.VICTORY.description"),
            [
                new EventOption(
                    this,
                    ScheduleEnterArchitect,
                    "PROCEED",
                    disableOnChosen: false,
                    isProceed: true),
            ]);
        return Task.CompletedTask;
    }

    private async Task AcceptChallenge()
    {
        if (Owner == null)
        {
            return;
        }

        if (LocalContext.IsMe(Owner))
        {
            foreach (var player in Owner.RunState.Players.Where(static player => player.Creature.IsAlive))
            {
                await CreatureCmd.Heal(player.Creature, player.Creature.MaxHp - player.Creature.CurrentHp);
            }

            // The preceding act boss stops replay recording, while this extra fight stays on the same map point.
            // Re-establish the initial snapshot before combat checksums begin.
            RunManager runManager = RunManager.Instance;
            if (runManager.CombatReplayWriter.IsEnabled && !runManager.CombatReplayWriter.IsRecordingReplay)
            {
                runManager.CombatReplayWriter.RecordInitialState(runManager.ToSave(null));
            }
        }

        EnterCombatWithoutExitingEvent<FriezaBossEncounter>(
            Array.Empty<Reward>(),
            shouldResumeAfterCombat: true);
    }

    private Task DeclineChallenge()
    {
        MarkVisited();
        return ScheduleEnterArchitect();
    }

    // 打赢或拒绝时才记录，战斗中途读档仍能重新进入；两处在联机各端都会执行。
    private void MarkVisited()
    {
        RunManager.Instance.DebugOnlyGetState()?.AddVisitedEvent(this);
    }

    private Task ScheduleEnterArchitect()
    {
        if (Owner == null || !LocalContext.IsMe(Owner))
        {
            return Task.CompletedTask;
        }

        // Leaving an event from inside its option task deadlocks EventRoom.Exit.
        // Run the transition next frame, after the option task has completed.
        Callable.From(() =>
        {
            TaskHelper.RunSafely(EnterArchitect());
        }).CallDeferred();
        return Task.CompletedTask;
    }

    private Task EnterArchitect()
    {
        if (Owner == null || !LocalContext.IsMe(Owner))
        {
            return Task.CompletedTask;
        }

        return RunManager.Instance.EnterRoom(new EventRoom(ModelDb.Event<TheArchitect>()));
    }
}
