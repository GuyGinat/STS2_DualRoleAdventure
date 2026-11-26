using System;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace LocalMultiControl.Scripts.Patch;

[HarmonyPatch(typeof(PlayerChoiceSynchronizer), nameof(PlayerChoiceSynchronizer.SyncLocalChoice))]
internal static class PlayerChoiceSynchronizerPatch
{
    private struct SenderState
    {
        internal bool IsPatched;
        internal ulong? PreviousContextNetId;
        internal ulong PreviousSenderId;
    }

    [HarmonyPrefix]
    private static void Prefix(Player player, ref SenderState __state)
    {
        __state = default;
        if (!LocalSelfCoopContext.IsEnabled || !LocalSelfCoopContext.UseSingleAdventureMode)
        {
            return;
        }

        if (RunManager.Instance.NetService is not LocalLoopbackHostGameService loopback)
        {
            return;
        }

        __state.IsPatched = true;
        __state.PreviousContextNetId = LocalContext.NetId;
        __state.PreviousSenderId = loopback.NetId;

        LocalContext.NetId = player.NetId;
        loopback.SetCurrentSenderId(player.NetId);
    }

    [HarmonyPostfix]
    private static void Postfix(ref SenderState __state)
    {
        RestoreSenderState(ref __state, "postfix");
    }

    [HarmonyFinalizer]
    private static Exception? Finalizer(Exception? __exception, ref SenderState __state)
    {
        RestoreSenderState(ref __state, "finalizer");
        return __exception;
    }

    private static void RestoreSenderState(ref SenderState state, string source)
    {
        if (!state.IsPatched)
        {
            return;
        }

        if (RunManager.Instance.NetService is LocalLoopbackHostGameService loopback && loopback.NetId != state.PreviousSenderId)
        {
            loopback.SetCurrentSenderId(state.PreviousSenderId);
        }

        LocalContext.NetId = state.PreviousContextNetId;
        state.IsPatched = false;
        LocalMultiControlLogger.Info($"PlayerChoice sender/context 已恢复: source={source}");
    }
}

[HarmonyPatch(typeof(GameActionPlayerChoiceContext), nameof(GameActionPlayerChoiceContext.SignalPlayerChoiceEnded))]
internal static class GameActionPlayerChoiceContextPatch
{
    [HarmonyPrefix]
    private static bool Prefix(GameActionPlayerChoiceContext __instance, ref Task __result)
    {
        if (!LocalSelfCoopContext.IsEnabled || !LocalSelfCoopContext.UseSingleAdventureMode)
        {
            return true;
        }

        __result = ResumeInLocalSelfCoopAsync(__instance);
        return false;
    }

    private static async Task ResumeInLocalSelfCoopAsync(GameActionPlayerChoiceContext context)
    {
        RunManager.Instance.ActionQueueSynchronizer.RequestResumeActionAfterPlayerChoice(context.Action);
        await context.Action.WaitForActionToResumeExecutingAfterPlayerChoice();
    }
}

[HarmonyPatch(typeof(HookPlayerChoiceContext), nameof(HookPlayerChoiceContext.SignalPlayerChoiceEnded))]
internal static class HookPlayerChoiceContextPatch
{
    [HarmonyPrefix]
    private static bool Prefix(HookPlayerChoiceContext __instance, ref Task __result)
    {
        if (!LocalSelfCoopContext.IsEnabled || !LocalSelfCoopContext.UseSingleAdventureMode)
        {
            return true;
        }

        __result = ResumeInLocalSelfCoopAsync(__instance);
        return false;
    }

    private static async Task ResumeInLocalSelfCoopAsync(HookPlayerChoiceContext context)
    {
        if (context.GameAction != null)
        {
            RunManager.Instance.ActionQueueSynchronizer.RequestResumeActionAfterPlayerChoice(context.GameAction);
            await context.GameAction.WaitForActionToResumeExecutingAfterPlayerChoice();
        }
    }
}

/// <summary>
/// Turn-start hooks (Gambling Chip, Toasty Mittens, Mayhem, ...) run inside a <see cref="HookPlayerChoiceContext"/>
/// that captures the local player id when the turn starts, which is always the controlled character. When the
/// chooser is another local character, SignalPlayerChoiceBegun treats them as a remote peer and never enqueues the
/// hook action, so the choice waits for a network message that never comes and the rest of that character's turn
/// start is lost (v0.114 playtest, 2026-11-26). This patch marks the chooser as local so the action is enqueued, then
/// switches control to the chooser once the action starts executing, right before the hand selection opens.
/// </summary>
[HarmonyPatch(typeof(HookPlayerChoiceContext), nameof(HookPlayerChoiceContext.SignalPlayerChoiceBegun))]
internal static class HookPlayerChoiceContextBegunPatch
{
    private static readonly FieldInfo? LocalPlayerIdField =
        AccessTools.Field(typeof(HookPlayerChoiceContext), "_localPlayerId");

    private static bool IsLocalCoopChooser(Player chooser)
    {
        return LocalSelfCoopContext.IsEnabled
            && LocalSelfCoopContext.UseSingleAdventureMode
            && RunManager.Instance.NetService is LocalLoopbackHostGameService
            && LocalSelfCoopContext.LocalPlayerIds.Contains(chooser.NetId);
    }

    [HarmonyPrefix]
    private static void Prefix(HookPlayerChoiceContext __instance, Player chooser)
    {
        if (!IsLocalCoopChooser(chooser) || __instance.GameAction != null || LocalPlayerIdField == null)
        {
            return;
        }

        object? current = LocalPlayerIdField.GetValue(__instance);
        if (current is ulong localId && localId != chooser.NetId)
        {
            LocalPlayerIdField.SetValue(__instance, chooser.NetId);
            LocalMultiControlLogger.Info(
                $"Hook choice for a backgrounded character marked local: chooser={chooser.NetId}, previous={localId}");
        }
    }

    [HarmonyPostfix]
    private static void Postfix(Player chooser, ref Task __result)
    {
        if (!IsLocalCoopChooser(chooser))
        {
            return;
        }

        __result = SwitchToChooserWhenStarted(__result, chooser);
    }

    private static async Task SwitchToChooserWhenStarted(Task begun, Player chooser)
    {
        await begun;

        // Another character's selection may still be open (their hook action paused for choice and the executor
        // moved on to this one). Switching now would tear down that selection, so wait for the shared hand to be free.
        int waitedFrames = 0;
        while (IsHandBusy() && waitedFrames < 36000)
        {
            await WaitOneFrame();
            waitedFrames++;
        }

        ulong currentPlayerId = LocalMultiControlRuntime.SessionState.CurrentControlledPlayerId
            ?? LocalContext.NetId
            ?? LocalSelfCoopContext.PrimaryPlayerId;
        if (currentPlayerId == chooser.NetId)
        {
            return;
        }

        LocalMultiControlLogger.Info(
            $"Hook choice starting for a backgrounded character; switching: current={currentPlayerId}, target={chooser.NetId}, waitedFrames={waitedFrames}");
        LocalMultiControlRuntime.SwitchControlledPlayerTo(chooser.NetId, "hook-choice-begun");
    }

    private static bool IsHandBusy()
    {
        NPlayerHand? hand = NCombatRoom.Instance?.Ui?.Hand;
        if (hand == null)
        {
            return false;
        }

        return hand.InCardPlay || hand.IsInCardSelection || (NTargetManager.Instance?.IsInSelection ?? false);
    }

    private static async Task WaitOneFrame()
    {
        SceneTree? tree = Engine.GetMainLoop() as SceneTree;
        if (tree == null)
        {
            await Task.Yield();
            return;
        }

        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
