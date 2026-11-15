using System.Collections.Generic;
using System.Linq;
using AgeOfAgi.Items.Definitions;

namespace AgeOfAgi.Items.Catalogs
{
    internal static class StoryItemCatalog
    {
        internal static IReadOnlyList<StoryItemDefinition> Load(IReadOnlyList<ItemDefinition> items, EncryptedItemCatalog encrypted)
        {
            const string path = "Data/story_items.csv";
            var result = new List<StoryItemDefinition>();
            var seen = new HashSet<string>();
            foreach (var row in CatalogCsvReader.ReadRows(CatalogCsvReader.ReadModFile(path), path,
                new[] { "item_id", "book_id", "detail_key" }))
            {
                string id = row.ReadItemId("item_id");
                if (!seen.Add(id) || !items.Any(item => item.ItemId == id && item.Kind == "story_item"))
                    throw row.Invalid("Require one unique story_item row: " + id);
                result.Add(new StoryItemDefinition(id, row.ReadString("book_id"), row.ReadString("detail_key"),
                    encrypted.TryGet(id, out var recipe) ? recipe.Work : 0));
            }
            if (items.Any(item => item.Kind == "story_item" && !seen.Contains(item.ItemId)))
                throw CatalogCsvReader.Error(path, "", "Every story_item requires a presentation entry.");
            return result;
        }
    }
}
