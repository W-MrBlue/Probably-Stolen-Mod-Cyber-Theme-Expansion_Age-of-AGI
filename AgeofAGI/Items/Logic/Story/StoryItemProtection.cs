using System;
using System.Linq;
using HarmonyLib;

namespace AgeOfAgi.Items.Logic.Story
{
    internal static class StoryItemProtection
    {
        internal const string Tag = "AGE_OF_AGI_TASK_ITEM";
        internal static bool Enabled;
        internal static Func<GameItem, bool> DiscardException;

        internal static void Bind(GameItem item)
        {
            item.EnableTag(Tag);
            item.EnableTag("NOT_FOR_RESALE");
            item.EnableTag("IMPORTANT_TAG");
        }

        internal static bool ContainsTaskItem(GameItem item) => item != null &&
            (item.IsTag(Tag) || GraphUtils.FindAllChildrenType<GameItem>(item).Any(child => child.IsTag(Tag)));

        private static bool Within(GameInventory inventory, GraphNodeStorage root) => root != null &&
            (ReferenceEquals(inventory, root) || GraphUtils.FindParentsType<GraphNodeStorage>(inventory).Contains(root));

        internal static bool BlocksPlacement(GameItem item, GameInventory inventory)
        {
            if (!Enabled || item == null || inventory == null || EmporiumEntry.Instance == null) return false;
            var entry = EmporiumEntry.Instance;
            bool trash = Within(inventory, entry.trashInvElement) || Within(inventory, entry.trashcan);
            bool ground = Within(inventory, entry.afterhourInventory);
            bool barterSale = Within(inventory, OverlayHandler.current?.currentBarterCharacter?.barterSellInventory);
            if (!trash && !ground && !barterSale) return false;
            if (!ContainsTaskItem(item)) return false;
            // The rescue script permits only the original drive itself in the
            // shop trash that night, never a container or outdoor ground.
            return !(trash && !ground && !barterSale && item.IsTag(Tag) && (DiscardException?.Invoke(item) ?? false) &&
                !GraphUtils.FindAllChildrenType<GameItem>(item).Any(child => !ReferenceEquals(child, item) && child.IsTag(Tag)));
        }
    }

    [HarmonyPatch(typeof(GameGridInventory), nameof(GameGridInventory.MayHaveValidInventorySlot))]
    internal static class StoryItemGridProtectionPatch
    {
        [HarmonyPrefix] internal static bool Prefix(GameGridInventory __instance, GameItem item, ref bool __result)
        {
            if (!StoryItemProtection.BlocksPlacement(item, __instance)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameSlotInventory), nameof(GameSlotInventory.MayHaveValidInventorySlot))]
    internal static class StoryItemSlotProtectionPatch
    {
        [HarmonyPrefix] internal static bool Prefix(GameSlotInventory __instance, GameItem item, ref bool __result)
        {
            if (!StoryItemProtection.BlocksPlacement(item, __instance)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameGridScrollableInventory), nameof(GameGridScrollableInventory.MayHaveValidInventorySlot))]
    internal static class StoryItemScrollableProtectionPatch
    {
        [HarmonyPrefix] internal static bool Prefix(GameGridScrollableInventory __instance, GameItem item, ref bool __result)
        {
            if (!StoryItemProtection.BlocksPlacement(item, __instance)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(StoreClient), nameof(StoreClient.IsClientRefusingItem))]
    internal static class StoryItemSaleProtectionPatch
    {
        [HarmonyPrefix] internal static bool Prefix(GameItem gameItem, ref bool __result)
        {
            if (!StoryItemProtection.Enabled || !StoryItemProtection.ContainsTaskItem(gameItem)) return true;
            __result = true;
            return false;
        }
    }
}
