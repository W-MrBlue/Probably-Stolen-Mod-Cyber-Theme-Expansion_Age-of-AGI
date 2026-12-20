using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfAgi.Items.Logic.NetworkSwitch;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class MainlineDelivery
    {
        private static bool delivering;

        internal static void Give(string key, string itemId)
        {
            var state = Mainline.Read();
            if (!state.Delivered.Contains(key) && !state.PendingItems.ContainsKey(key))
            {
                state.PendingItems.Add(key, itemId);
                Mainline.Save(state);
            }
            Retry();
        }

        internal static bool Owns(string id) => PlayerStore.HasInstance &&
            PlayerStore.Instance.FindAllItem().Any(item => item.identifier == id && GeneralHelper.IsItemOwned(item));

        internal static GameItem FindOwned(string localId) => !PlayerStore.HasInstance ? null : PlayerStore.Instance.FindAllItem()
            .FirstOrDefault(item => item.identifier == ModConstants.ModId + "." + localId && GeneralHelper.IsItemOwned(item));

        internal static string[] MissingEquipment()
        {
            var items = PlayerStore.Instance.FindAllItem().Where(GeneralHelper.IsItemOwned).ToArray();
            var pending = Mainline.Read().PendingItems.Values;
            var missing = new List<string>();
            if (!items.Any(item => item.identifier == NetworkSwitchUpgrades.SwitchId) && !pending.Contains(NetworkSwitchUpgrades.SwitchId))
                missing.Add(NetworkSwitchUpgrades.SwitchId);
            foreach (int index in new[] { NetworkSwitchUpgrades.NetworkAccessUpgrade, NetworkSwitchUpgrades.PacketDisguiseUpgrade })
            {
                string id = NetworkSwitchUpgrades.ModuleIdPrefix + index;
                if (!items.Any(item => item.identifier == id || NetworkSwitchUpgrades.HasUpgrade(item, index)) && !pending.Contains(id))
                    missing.Add(id);
            }
            return missing.ToArray();
        }

        internal static void Retry()
        {
            if (delivering || !Mainline.Ready || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            delivering = true;
            bool deliveredAny = false;
            try
            {
                foreach (var entry in Mainline.Read().PendingItems.ToArray())
                {
                    GameItem item = DirectoryMaster.Item(entry.Value);
                    GeneralHelper.SetItemOwned(item);
                    bool placed = false;
                    try
                    {
                        placed = TryPlace(item);
                        if (!placed) continue;
                        var state = Mainline.Read();
                        state.PendingItems.Remove(entry.Key);
                        state.Delivered.Add(entry.Key);
                        if (entry.Key == "guide") state.Mark("guide", Mainline.Day);
                        if (entry.Key == "quorra_note") state.Mark("note_received", Mainline.Day);
                        Mainline.Save(state);
                        deliveredAny = true;
                        AudioManager.Instance?.TryPlayOne(item.soundDragEnd);
                    }
                    finally { if (!placed) item.Destroy(); }
                }
            }
            finally { delivering = false; }
            if (deliveredAny) Mainline.Tick();
        }

        internal static bool TryPlace(GameItem item)
        {
            var front = EmporiumEntry.Instance.frontInvinvElement;
            if (front == null) return false;
            int maxX = front.inventoryShape.width - item.modifiedShape.globalWidth;
            int maxY = front.inventoryShape.height - item.modifiedShape.globalHeight;
            var positions = new List<(int X, int Y, int Distance)>();
            int middle = maxX / 2;
            for (int y = maxY; y >= 0; y--)
                for (int x = 0; x <= maxX; x++)
                    positions.Add((x, y, (x - middle) * (x - middle) + (y - maxY) * (y - maxY)));
            foreach (var position in positions.OrderBy(value => value.Distance).ThenByDescending(value => value.Y).ThenBy(value => value.X))
            {
                SlotMarker slot = front.TryInventorySlot(item, new GridShapeBuilder(item.modifiedShape).SetPosition(position.X, position.Y));
                if (slot != null && slot.IsValid() && slot.TryAcceptOnce(item.unitCount) == item.unitCount) return true;
            }
            return false;
        }
    }
}
