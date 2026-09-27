using System;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;

namespace LocalMultiControl.Scripts.Runtime;

/// <summary>
/// The top bar is rebound to the controlled character on every switch by calling the vanilla
/// Initialize methods again. Those only SUBSCRIBE (NTopBarGold.Initialize adds `GoldChanged`,
/// NTopBarHp.Initialize adds `CurrentHpChanged`/`MaxHpChanged`); vanilla unsubscribes just once, when the
/// node leaves the tree, because in a normal run it is initialized once. So each switch stacked another
/// subscription on another player.
///
/// The visible symptom was the gold counter losing its count-down animation: a mirrored gold change fires
/// the handler once per stacked subscription, and the second call computes a delta of 0, zeroing
/// `_additionalGold` and ending the animation loop that is already running.
///
/// Detaching every stacked handler from every player before re-binding also repairs subscriptions leaked
/// earlier in the same run.
/// </summary>
internal static class LocalTopBarRebindHygiene
{
    private const int MaxHandlerRemovals = 64;

    public static void DetachTopBarHandlers(NTopBar topBar, RunState runState)
    {
        try
        {
            foreach (Player player in runState.Players)
            {
                RemoveHandlers(player, nameof(Player.GoldChanged), topBar.Gold);

                if (player.Creature is { } creature)
                {
                    RemoveHandlers(creature, "CurrentHpChanged", topBar.Hp);
                    RemoveHandlers(creature, "MaxHpChanged", topBar.Hp);
                }
            }
        }
        catch (Exception exception)
        {
            LocalMultiControlLogger.Warn($"Failed to detach stale top-bar handlers: {exception.Message}");
        }
    }

    /// <summary>
    /// Removes every handler of <paramref name="eventName"/> whose target is <paramref name="owner"/>.
    /// The event's backing field carries the same name, so the invocation list can be inspected.
    /// </summary>
    private static void RemoveHandlers(object source, string eventName, Node owner)
    {
        EventInfo? eventInfo = source.GetType().GetEvent(eventName);
        FieldInfo? backingField = AccessTools.Field(source.GetType(), eventName);
        if (eventInfo == null || backingField == null)
        {
            return;
        }

        for (int removed = 0; removed < MaxHandlerRemovals; removed++)
        {
            if (backingField.GetValue(source) is not Delegate current)
            {
                return;
            }

            Delegate? stale = current.GetInvocationList().FirstOrDefault((handler) => ReferenceEquals(handler.Target, owner));
            if (stale == null)
            {
                return;
            }

            eventInfo.RemoveEventHandler(source, stale);
        }

        LocalMultiControlLogger.Warn($"Top-bar handler cleanup hit the removal cap for {eventName}.");
    }
}
