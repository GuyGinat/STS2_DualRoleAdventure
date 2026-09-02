using System;
using Godot;
using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace LocalMultiControl.Scripts.Patch;

[HarmonyPatch(typeof(NCardPlayQueue), "OnActionEnqueued")]
internal static class NCardPlayQueueOnActionEnqueuedFailSafePatch
{
    private static ulong _lastLogAtMs;

    /// <summary>
    /// Diagnostic for the "Broken Card" mini-cards in the play queue: when a queued play's
    /// NetCombatCard cannot be resolved, the game falls back to the base model id and then
    /// to DeprecatedCard. Log the identifiers so the failure can be pinned from a play log.
    /// </summary>
    [HarmonyPrefix]
    private static void Prefix(GameAction action)
    {
        if (!LocalSelfCoopContext.IsEnabled || action is not PlayCardAction playCardAction)
        {
            return;
        }

        if (playCardAction.NetCombatCard.ToCardModelOrNull() == null)
        {
            LocalMultiControlLogger.Warn(
                $"Play-queue card unresolved: combatCardIndex={playCardAction.NetCombatCard.CombatCardIndex}, modelId={playCardAction.CardModelId}, owner={playCardAction.OwnerId} — UI will fall back to the base card or show Broken Card.");
        }
    }

    [HarmonyFinalizer]
    private static Exception? Finalizer(Exception? __exception, GameAction action)
    {
        if (!LocalSelfCoopContext.IsEnabled || __exception is not NullReferenceException)
        {
            return __exception;
        }

        ulong now = Time.GetTicksMsec();
        if (now - _lastLogAtMs >= 600)
        {
            _lastLogAtMs = now;
            LocalMultiControlLogger.Warn(
                $"动作队列UI入队触发空引用，已拦截避免阻塞: action={action?.ToString() ?? "null"}, context={LocalContext.NetId?.ToString() ?? "null"}");
        }

        TryRecoverActionOwnerContext();
        return null;
    }

    private static void TryRecoverActionOwnerContext()
    {
        if (!RunManager.Instance.IsInProgress)
        {
            return;
        }

        ulong playerId = LocalContext.NetId ?? LocalSelfCoopContext.PrimaryPlayerId;
        if (playerId == 0)
        {
            return;
        }

        LocalMultiControlRuntime.AlignContextForActionOwner(playerId, "action-queue-ui-failsafe");
    }
}

[HarmonyPatch(typeof(ActionQueueSynchronizer), "RequestEnqueue", new[] { typeof(GameAction) })]
internal static class ActionQueueSynchronizerRequestEnqueueFailSafePatch
{
    private static ulong _lastLogAtMs;

    [HarmonyPrefix]
    private static void Prefix(GameAction action)
    {
        if (!LocalSelfCoopContext.IsEnabled || !RunManager.Instance.IsInProgress || !CombatManager.Instance.IsInProgress)
        {
            return;
        }

        ActionSynchronizerCombatState syncState = RunManager.Instance.ActionQueueSynchronizer.CombatState;
        if (syncState == ActionSynchronizerCombatState.PlayPhase)
        {
            return;
        }

        if (action is not PlayCardAction && action is not EndPlayerTurnAction)
        {
            return;
        }

        int round = NCombatRoom.Instance?.Ui != null
            ? (AccessTools.Field(typeof(NEndTurnButton), "_combatState")?.GetValue(NCombatRoom.Instance.Ui.EndTurnButton) as CombatState)?.RoundNumber ?? -1
            : -1;
        ulong playerId = LocalContext.NetId ?? LocalSelfCoopContext.PrimaryPlayerId;
        LocalMultiControlRuntime.RecordFlowBlockSignal(
            "deferred_play_detected_during_enemy_turn",
            syncState.ToString(),
            playerId,
            "RequestEnqueue",
            round);
    }

    [HarmonyFinalizer]
    private static Exception? Finalizer(Exception? __exception, GameAction action)
    {
        if (!LocalSelfCoopContext.IsEnabled || __exception is not NullReferenceException)
        {
            return __exception;
        }

        ulong now = Time.GetTicksMsec();
        if (now - _lastLogAtMs >= 600)
        {
            _lastLogAtMs = now;
            LocalMultiControlLogger.Warn(
                $"RequestEnqueue 空引用已拦截，避免阻塞: action={action?.ToString() ?? "null"}, context={LocalContext.NetId?.ToString() ?? "null"}");
        }

        ulong playerId = LocalContext.NetId ?? LocalSelfCoopContext.PrimaryPlayerId;
        if (playerId != 0)
        {
            LocalMultiControlRuntime.AlignContextForActionOwner(playerId, "request-enqueue-failsafe");
        }

        return null;
    }
}
