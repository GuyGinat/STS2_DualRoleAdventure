using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace LocalMultiControl.Scripts.Runtime;

// Since v0.114.0 the game keeps one MerchantInventory per player in RunManager.MerchantSynchronizer
// (built on MerchantRoom entry, Blitz-aware) and purchases resolve against LocalContext's player.
// The mod used to build and cache its own per-character inventories; it now only points the shop
// UI at the controlled character's vanilla inventory.
internal static class LocalMerchantInventoryRuntime
{
    public static void Clear()
    {
    }

    public static MerchantInventory GetOrCreateInventory(MerchantRoom room, Player player)
    {
        return RunManager.Instance.MerchantSynchronizer.GetInventoryFor(player);
    }

    public static void BindInventoryToRoom(MerchantRoom room, Player player, MerchantInventory inventory)
    {
        // The synchronizer already owns the per-player inventory; nothing to bind.
    }

    public static void RefreshShopRoomForPlayer(ulong playerId)
    {
        RunState? runState = RunManager.Instance.DebugOnlyGetState();
        if (runState == null || runState.CurrentRoom is not MerchantRoom)
        {
            return;
        }

        if (runState.GetPlayer(playerId) == null || NMerchantRoom.Instance == null)
        {
            return;
        }

        // The Blitz merchant room needs preloaded per-inventory assets; only the standard room is rebuilt.
        if (runState.GameMode == GameMode.Blitz)
        {
            LocalMultiControlLogger.Info($"Blitz 商店不重建界面: player={playerId}");
            return;
        }

        NStandardMerchantRoom? refreshedRoomNode = NStandardMerchantRoom.Create(runState.Players);
        if (refreshedRoomNode == null)
        {
            return;
        }

        NRun.Instance?.SetCurrentRoom(refreshedRoomNode);
        LocalMultiControlLogger.Info($"商店界面已切换到当前角色库存: player={playerId}");
    }
}
