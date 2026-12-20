using System.Collections.Generic;
using System.Linq;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class StoryEvidencePresentation
    {
        internal static bool Ensure(StorySession session, string nodeId, string[] itemIds)
        {
            string flag = "evidence_presented_" + nodeId;
            if (session.State.Has(flag)) return true;
            if (!TryPresent(itemIds)) return false;
            session.Flag(flag);
            return true;
        }

        internal static bool TryPresent(params string[] itemIds)
        {
            if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null) return false;
            var front = EmporiumEntry.Instance.frontInvinvElement;
            if (front == null) return false;
            var owned = PlayerStore.Instance.FindAllItem().Where(GeneralHelper.IsItemOwned).ToArray();
            var slots = new List<SlotMarker>();
            foreach (string id in itemIds)
            {
                var document = owned.Where(item => item.identifier == id)
                    .OrderByDescending(item => ReferenceEquals(item.parentInventory, front)).FirstOrDefault();
                if (document == null) return false;
                if (ReferenceEquals(document.parentInventory, front)) continue;
                if (document.parentInventory == null || !document.MayRemove() || document.MaxNumRemove() < document.unitCount) return false;
                SlotMarker selected = null;
                for (int y = front.inventoryShape.height - document.modifiedShape.globalHeight; y >= 0 && selected == null; y--)
                    for (int x = 0; x <= front.inventoryShape.width - document.modifiedShape.globalWidth; x++)
                    {
                        GridShape shape = new GridShapeBuilder(document.modifiedShape).SetPosition(x, y);
                        if (slots.Any(slot => Overlaps(slot.itemGridShape, shape))) continue;
                        var candidate = front.TryInventorySlot(document, shape);
                        if (candidate == null || !candidate.IsValid() || candidate.numTransfer < document.unitCount) continue;
                        selected = candidate;
                        break;
                    }
                if (selected == null) return false;
                slots.Add(selected);
            }

            // Reserve room for both originals before moving either document.
            // Keep source snapshots so a rejected native insertion loses no item.
            var sources = slots.Select(slot => (Item: slot.item, Inventory: slot.item.parentInventory,
                Shape: slot.item.modifiedShape.Clone())).ToArray();
            bool committed = false;
            try
            {
                foreach (var slot in slots)
                {
                    if (!slot.item.MayRemove() || slot.item.MaxNumRemove() < slot.item.unitCount) return false;
                    var checkedSlot = front.TryInventorySlot(slot.item, slot.itemGridShape);
                    if (checkedSlot == null || !checkedSlot.IsValid() ||
                        checkedSlot.TryAcceptOnce(slot.item.unitCount) != slot.item.unitCount ||
                        !ReferenceEquals(slot.item.parentInventory, front)) return false;
                }
                committed = true;
                return true;
            }
            finally
            {
                if (!committed)
                    foreach (var source in sources)
                    {
                        if (ReferenceEquals(source.Item.parentInventory, source.Inventory)) continue;
                        source.Item.parentInventory?.Expel(source.Item);
                        source.Item.modifiedShape = source.Shape;
                        source.Inventory.UncheckedAccept(source.Item);
                    }
            }
        }

        private static bool Overlaps(GridShape first, GridShape second)
        {
            for (int y = second.minY; y < second.minY + second.globalHeight; y++)
                for (int x = second.minX; x < second.minX + second.globalWidth; x++)
                    if (first.Get(x, y) != 0 && second.Get(x, y) != 0) return true;
            return false;
        }
    }
}
