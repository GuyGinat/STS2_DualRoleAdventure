using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace LocalMultiControl.Scripts.Patch;

/// <summary>
/// The on-screen hand only ever shows the controlled character's cards. Card-move tweens decide their
/// destination when they start, so a draw (or a cancelled play returning to hand) that finishes after a
/// switch would add the PREVIOUS character's card node to the new character's hand: a foreign holder
/// that later removals hit instead of the right one, and past 10 holders RefreshLayout throws.
/// Such nodes are returned to the pool instead; the card stays in its owner's Hand pile and gets a fresh
/// node when that character is controlled again (the switch rebuilds the hand from the pile).
/// All callers of NPlayerHand.Add ignore the returned holder.
/// </summary>
[HarmonyPatch(typeof(NPlayerHand), nameof(NPlayerHand.Add))]
internal static class NPlayerHandAddGuardPatch
{
    [HarmonyPrefix]
    private static bool PrefixAdd(NCard card, ref NHandCardHolder __result)
    {
        if (!LocalSelfCoopContext.IsEnabled || card.Model?.Owner == null || LocalContext.IsMe(card.Model.Owner))
        {
            return true;
        }

        LocalMultiControlLogger.Info(
            $"Blocked a card node from another character entering the hand: card={card.Model.Id}, owner={card.Model.Owner.NetId}, controlled={LocalContext.NetId}");
        card.QueueFreeSafely();
        __result = null!;
        return false;
    }
}
