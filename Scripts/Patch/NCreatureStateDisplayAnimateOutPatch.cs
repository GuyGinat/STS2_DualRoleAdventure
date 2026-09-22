using System.Reflection;
using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace LocalMultiControl.Scripts.Patch;

/// <summary>
/// Party status ("alwaysShowPartyStatus", default on) keeps every character's and pet's HP bar visible.
/// Vanilla only fades a state display out from two hover paths, both meant for real remote players:
/// hovering off a "remote" creature (NCreature.OnUnfocus) and hiding the local player's own bar while a
/// remote one is hovered (NCreature.SetRemotePlayerFocused). With local characters those fades fought the
/// party-status refresh — bars blinked out on hover-off and back in up to 0.4 s later. Skip them for living
/// player/pet creatures; enemies and dead creatures keep vanilla behaviour.
/// Hovering also calls AnimateIn(FromHidden), which snaps alpha to 0 and fades back in — a blink on a bar
/// that is already fully shown; that call is skipped for the same creatures.
/// </summary>
[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.AnimateOut))]
internal static class NCreatureStateDisplayAnimateOutPatch
{
    private static readonly FieldInfo? CreatureField = AccessTools.Field(typeof(NCreatureStateDisplay), "_creature");

    [HarmonyPrefix]
    private static bool PrefixAnimateOut(NCreatureStateDisplay __instance)
    {
        return !IsKeptVisiblePartyBar(__instance);
    }

    internal static bool IsKeptVisiblePartyBar(NCreatureStateDisplay stateDisplay)
    {
        if (!LocalSelfCoopContext.IsEnabled
            || !CombatManager.Instance.IsInProgress
            || !LocalModSettings.GetBool("alwaysShowPartyStatus", defaultValue: true))
        {
            return false;
        }

        if (CreatureField?.GetValue(stateDisplay) is not Creature creature || !creature.IsAlive)
        {
            return false;
        }

        return creature.IsPlayer || creature.PetOwner != null;
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.AnimateIn))]
internal static class NCreatureStateDisplayAnimateInPatch
{
    [HarmonyPrefix]
    private static bool PrefixAnimateIn(NCreatureStateDisplay __instance, HealthBarAnimMode mode)
    {
        bool alreadyShown = __instance.Visible && __instance.Modulate.A >= 0.99f;
        return !(mode == HealthBarAnimMode.FromHidden
                 && alreadyShown
                 && NCreatureStateDisplayAnimateOutPatch.IsKeptVisiblePartyBar(__instance));
    }
}
