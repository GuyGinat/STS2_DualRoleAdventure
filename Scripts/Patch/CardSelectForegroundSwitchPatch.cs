using Godot;
using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace LocalMultiControl.Scripts.Patch;

internal static class CardSelectForegroundSwitchPatch
{
    private static bool TryGetRejectReason(out string reason, bool allowOutsidePlayPhase = false)
    {
        reason = string.Empty;
        if (!RunManager.Instance.IsInProgress || !CombatManager.Instance.IsInProgress)
        {
            reason = "combat-not-in-progress";
            return true;
        }

        NCombatUi? combatUi = NCombatRoom.Instance?.Ui;
        if (combatUi == null)
        {
            reason = "combat-ui-null";
            return true;
        }

        NPlayerHand hand = combatUi.Hand;
        if (hand.InCardPlay)
        {
            reason = "hand-in-card-play";
            return true;
        }

        if (hand.IsInCardSelection)
        {
            reason = "hand-in-card-selection";
            return true;
        }

        if (NTargetManager.Instance?.IsInSelection ?? false)
        {
            reason = "target-selecting";
            return true;
        }

        ActionSynchronizerCombatState syncState = RunManager.Instance.ActionQueueSynchronizer.CombatState;
        if (syncState != ActionSynchronizerCombatState.PlayPhase && !allowOutsidePlayPhase)
        {
            reason = $"sync-{syncState}";
            return true;
        }

        return false;
    }

    private static void EnsureForegroundForCombatChoice(Player player, string source, bool immediate = false)
    {
        if (!LocalSelfCoopContext.IsEnabled || !LocalSelfCoopContext.UseSingleAdventureMode)
        {
            return;
        }

        if (!LocalSelfCoopContext.LocalPlayerIds.Contains(player.NetId))
        {
            return;
        }

        ulong currentPlayerId = LocalMultiControlRuntime.SessionState.CurrentControlledPlayerId
            ?? LocalContext.NetId
            ?? LocalSelfCoopContext.PrimaryPlayerId;
        if (currentPlayerId == player.NetId)
        {
            return;
        }

        if (TryGetRejectReason(out string reason, allowOutsidePlayPhase: immediate))
        {
            LocalMultiControlRuntime.RecordFlowBlockSignal(
                "foreground_switch_rejected_due_to_state",
                reason,
                player.NetId,
                source,
                round: -1);
            LocalMultiControlLogger.Info(
                $"战斗选牌切前台已跳过: source={source}, target={player.NetId}, reason={reason}");
            return;
        }

        if (immediate)
        {
            // Hand selections (Gambling Chip, Toasty Mittens, Armaments-style effects) render on the shared
            // NPlayerHand, which only shows the controlled character's cards. They often start during turn
            // start (AfterPlayerTurnStart, before PlayPhase), and a deferred switch arrives after the hand is
            // already in selection mode and gets rejected, so the prompt opened on the wrong hand
            // (Workshop report, 2026-11-02). Switch synchronously before the selection opens.
            LocalMultiControlLogger.Info(
                $"Hand selection for a backgrounded character; switching now: source={source}, current={currentPlayerId}, target={player.NetId}");
            LocalMultiControlRuntime.SwitchControlledPlayerTo(player.NetId, $"combat-choice-{source}");
            return;
        }

        LocalMultiControlLogger.Info(
            $"检测到战斗选牌请求来自后台角色，准备延迟切换前台进行手选: source={source}, current={currentPlayerId}, target={player.NetId}");
        Callable.From(delegate
        {
            if (TryGetRejectReason(out string deferredReason))
            {
                LocalMultiControlRuntime.RecordFlowBlockSignal(
                    "foreground_switch_rejected_due_to_state",
                    $"{deferredReason}-deferred",
                    player.NetId,
                    source,
                    round: -1);
                LocalMultiControlLogger.Info(
                    $"战斗选牌延迟切前台已取消: source={source}, target={player.NetId}, reason={deferredReason}");
                return;
            }

            LocalMultiControlRuntime.SwitchControlledPlayerTo(player.NetId, $"combat-choice-{source}");
        }).CallDeferred();
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromSimpleGrid))]
    [HarmonyPrefix]
    private static void FromSimpleGridPrefix(Player player)
    {
        EnsureForegroundForCombatChoice(player, "FromSimpleGrid");
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromHand))]
    [HarmonyPrefix]
    private static void FromHandPrefix(PlayerChoiceContext context, Player player)
    {
        // Hook choices (turn-start relics) are switched by HookPlayerChoiceContextBegunPatch once their action runs;
        // switching here, during turn setup, would steal the hand from another character's pending choice.
        if (context is HookPlayerChoiceContext)
        {
            return;
        }

        EnsureForegroundForCombatChoice(player, "FromHand", immediate: true);
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromHandForUpgrade))]
    [HarmonyPrefix]
    private static void FromHandForUpgradePrefix(PlayerChoiceContext context, Player player)
    {
        if (context is HookPlayerChoiceContext)
        {
            return;
        }

        EnsureForegroundForCombatChoice(player, "FromHandForUpgrade", immediate: true);
    }
}
