using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalMultiControl.Scripts.Runtime;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace LocalMultiControl.Scripts.Patch;

// v0.114.0 added a cardSource parameter; every other Kill overload now funnels into this one,
// and some callers call it directly, so the old (creatures, force) overload would miss kills.
[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Kill), new[] { typeof(IReadOnlyCollection<Creature>), typeof(CardModel), typeof(bool) })]
internal static class CreatureCmdKillWinCheckPatch
{
    [HarmonyPostfix]
    private static void Postfix(IReadOnlyCollection<Creature> creatures, ref Task __result)
    {
        if (!LocalSelfCoopContext.IsEnabled || creatures.Count == 0)
        {
            return;
        }

        bool hasEnemy = creatures.Any((creature) => creature != null && creature.IsEnemy);
        if (!hasEnemy)
        {
            return;
        }

        __result = WrapWithImmediateWinCheck(__result);
    }

    private static async Task WrapWithImmediateWinCheck(Task originalTask)
    {
        await originalTask;
        if (!CombatManager.Instance.IsInProgress)
        {
            return;
        }

        CombatState? state = CombatManager.Instance.DebugOnlyGetState();
        if (state == null || state.CurrentSide != CombatSide.Player)
        {
            return;
        }

        if (state.Enemies.Any((enemy) => enemy != null && enemy.IsAlive && enemy.IsPrimaryEnemy))
        {
            return;
        }

        LocalMultiControlLogger.Info("检测到敌方已全部死亡，立即触发战斗胜利结算。");
        await CombatManager.Instance.CheckWinCondition();
    }
}
