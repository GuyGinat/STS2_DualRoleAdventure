using System;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;

namespace LocalMultiControl.Scripts.Patch;

[HarmonyPatch(typeof(UsePotionAction), "ExecuteAction")]
internal static class UsePotionActionWatchdogPatch
{
    private const int WarnThresholdMs = 2000;

    private static int _watchIdSeed;

    [HarmonyPostfix]
    private static void Postfix(UsePotionAction __instance, Task __result)
    {
        if (!LocalSelfCoopContext.IsEnabled || !LocalSelfCoopContext.UseSingleAdventureMode)
        {
            return;
        }

        int watchId = Interlocked.Increment(ref _watchIdSeed);
        _ = WatchAsync(__instance, __result, watchId);
    }

    private static async Task WatchAsync(UsePotionAction action, Task executionTask, int watchId)
    {
        await Task.Delay(WarnThresholdMs);
        if (!executionTask.IsCompleted)
        {
            LocalMultiControlLogger.Warn($"药水动作等待选择超过{WarnThresholdMs}ms，可能导致队列阻塞: watchId={watchId}, action={action}");
        }

        try
        {
            await executionTask;
        }
        catch (Exception exception)
        {
            // The game's TaskHelper.RunSafely logs faults but silently drops OperationCanceledException,
            // so a cancelled potion action (TODO.md §B: cross-character selection potions doing nothing)
            // left no trace. Log every failure with its stack.
            LocalMultiControlLogger.Warn(
                $"Potion action ended with {exception.GetType().Name}: watchId={watchId}, action={action}\n{exception}");
        }
    }
}

/// <summary>
/// Diagnostics for TODO.md §B: logs the owner/target/controlled character when a potion's effect starts
/// and how its OnUse task ended (completed, faulted or cancelled, with the stack).
/// </summary>
[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.OnUseWrapper))]
internal static class PotionOnUseDiagnosticsPatch
{
    [HarmonyPostfix]
    private static void Postfix(PotionModel __instance, Creature? target, ref Task __result)
    {
        if (!LocalSelfCoopContext.IsEnabled)
        {
            return;
        }

        LocalMultiControlLogger.Info(
            $"Potion use begin: potion={__instance.Id.Entry}, owner={__instance.Owner.NetId}, target={target?.Player?.NetId.ToString() ?? target?.LogName ?? "none"}, controlled={LocalContext.NetId}");
        __result = TrackAsync(__result, __instance.Id.Entry, __instance.Owner.NetId);
    }

    private static async Task TrackAsync(Task useTask, string potionId, ulong ownerId)
    {
        try
        {
            await useTask;
            LocalMultiControlLogger.Info($"Potion use completed: potion={potionId}, owner={ownerId}");
        }
        catch (Exception exception)
        {
            LocalMultiControlLogger.Warn(
                $"Potion use ended with {exception.GetType().Name}: potion={potionId}, owner={ownerId}\n{exception}");
            throw;
        }
    }
}
