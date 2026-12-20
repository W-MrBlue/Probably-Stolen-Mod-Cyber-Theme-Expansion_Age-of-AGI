using System.Collections.Generic;
using System.Linq;
using AgeOfAgi.Items.Logic.ComplexData;
using AgeOfAgi.Items.Logic.ElectronicStorage;
using AgeOfAgi.Items.Logic.NetworkSwitch;
using AgeOfAgi.Npcs.Stories;
using HarmonyLib;

namespace AgeOfAgi.Npcs
{
    internal static class JacksonCodeStorageStock
    {
        private static bool enabled;

        internal static void Enable()
        {
            enabled = true;
        }

        private static bool Ready => enabled && PlayerStore.HasInstance && EmporiumEntry.Instance != null;

        // Native blank DNA disks are sold only in the regular shop inventory.
        internal static void OfferBlankContainers()
        {
            if (!Ready || !ModHelper.IsNetworkUpgradeUnlocked("PLANT_DNA") ||
                DirectoryMaster.GetFactory<GameItem>(ComplexDataState.ItemId) == null ||
                EmporiumEntry.Instance.frontInvinvElement.childItems.Any(item =>
                    ComplexDataState.IsEmpty(item) && !GeneralHelper.IsItemOwned(item))) return;

            int count = RNG.GetRandomInt(0, 3);
            for (int i = 0; i < count; i++)
                PlayerStore.Instance.AddDirectSellingItemToTable(DirectoryMaster.Item(ComplexDataState.ItemId));
        }

        // Called only after the native ordinary or special shop stock is placed.
        internal static void Offer(List<GameItem> ownedItems)
        {
            if (!Ready) return;
            OfferItem(NetworkSwitchUpgrades.SwitchId, ElectronicsTrader.UpgradeId, false);
            OfferItem(ElectronicStorageRuntime.CodeContainerId, NightShiftClient.UpgradeId, true);
            OfferItem(ModConstants.ModId + ".server_guide", ElectronicsTrader.UpgradeId, true, 50);
            if (Mainline.Has("guide"))
                OfferItem(ModConstants.ModId + ".ai_research_guide", NightShiftClient.UpgradeId, true, 50);
        }

        private static void OfferItem(string itemId, string upgradeId, bool onlyWhenMissing, int chance = 100)
        {
            if (!ModHelper.IsNetworkUpgradeUnlocked(upgradeId) ||
                DirectoryMaster.GetFactory<GameItem>(itemId) == null ||
                (onlyWhenMissing && PlayerStore.Instance.FindAllItem().Any(item => item.identifier == itemId)) ||
                EmporiumEntry.Instance.frontInvinvElement.childItems.Any(item =>
                item.identifier == itemId && !GeneralHelper.IsItemOwned(item))) return;
            if (chance < 100 && !RNG.Roll(chance)) return;
            PlayerStore.Instance.AddDirectSellingItemToTable(DirectoryMaster.Item(itemId));
        }

        internal static void Shutdown()
        {
            enabled = false;
        }
    }

    [HarmonyPatch(typeof(StoreClientList), nameof(StoreClientList.PlaceInventorInventory), new[] { typeof(bool) })]
    internal static class JacksonShopStockPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(bool isVisitingPlayerStore)
        {
            if (isVisitingPlayerStore) return;
            OfferShopStock();
            JacksonCodeStorageStock.OfferBlankContainers();
        }

        internal static void OfferShopStock()
        {
            if (!PlayerStore.HasInstance) return;
            JacksonCodeStorageStock.Offer(null);
            ElectronicsSignAttraction.OfferSign(PlayerStore.Instance.FindAllItem());
        }
    }

    [HarmonyPatch(typeof(StoreClientList), nameof(StoreClientList.PlaceInventorSpecialStock))]
    internal static class JacksonSpecialStockPatch
    {
        [HarmonyPostfix]
        internal static void Postfix() => JacksonShopStockPatch.OfferShopStock();
    }
}
