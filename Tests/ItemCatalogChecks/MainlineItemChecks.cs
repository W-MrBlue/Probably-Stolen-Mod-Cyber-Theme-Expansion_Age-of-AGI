using System;
using System.Linq;
using AgeOfAgi;
using AgeOfAgi.Items;
using AgeOfAgi.Items.Catalogs;
using AgeOfAgi.Items.Logic.Story;

internal static class MainlineItemChecks
{
    internal static void Run()
    {
        const string input = "age_of_agi.fixture_secret", document = "age_of_agi.fixture_document";
        var definitions = new[]
        {
            new ItemDefinition(input, "story_item", "gpu0", 19, "fixture_secret_name", "", types: new[] { "document" }, audioPreset: "small_module"),
            new ItemDefinition(document, "story_item", "gpu0", 23, "fixture_document_name", "", types: new[] { "document" }, audioPreset: "paper_sheet")
        };
        var mod = Program.PrepareLoadedMod(definitions);
        ModHelper.FileOverrides["Data/story_items.csv"] = "item_id,book_id,detail_key\n" + input + ",,\n" + document + ",fixture_story_book,\n";
        ModHelper.FileOverrides[EncryptedItemCatalog.CatalogPath] = "item_id,work,task_type,output_item_id,required_switch_upgrades\n" + input + ",11.25,computing," + document + ",\n";
        try
        {
            var factories = ItemFactoryDirectory.CreateFactories(new CatalogItemFactory(mod.Manifest), definitions);
            var encrypted = factories[input]();
            var paper = factories[document]();
            Assert(encrypted.IsTag("NOT_FOR_RESALE") && encrypted.IsTag("IMPORTANT_TAG") && encrypted.unitValue == 19 &&
                encrypted.GetTagReadonly(StoryItemPresentation.WorkTag).GetFloat() == 11.25f,
                "Story items use catalog prices and frozen recipe work while blocking ordinary resale.");
            Assert(paper.IsTag("GUIDE_PAPER_TAG") && paper.onActivateSlotItemFunc != null && paper.flavorText == "" && paper.shortDescription == "",
                "A readable story document binds its native book while preserving intentionally blank descriptions.");
            int panels = PaperUI.Created.Count;
            PlayerStore.Instance = null; PlayerStore.ForbidLazyCreation = true;
            paper.onActivateSlotItemFunc(paper, null, null);
            Assert(PaperUI.Created.Count == panels, "A stale document callback cannot create scene state from the menu.");
            PlayerStore.ForbidLazyCreation = false; PlayerStore.Instance = new PlayerStore();
            HealthData.ReadingAllowed = false;
            paper.onActivateSlotItemFunc(paper, null, null);
            Assert(PaperUI.Created.Count == panels, "Direct activation respects native reading restrictions.");
            HealthData.ReadingAllowed = true;
            paper.onActivateSlotItemFunc(paper, null, null);
            var panel = PaperUI.Created.Last();
            Assert(panel.Id == ModConstants.ModId + ":fixture_story_book", "Story documents route through the native paper registry.");
            paper.SetValue(41); paper.DisableTag("NOT_FOR_RESALE"); paper.onLoaded(paper);
            Assert(paper.unitValue == 41 && paper.IsTag("NOT_FOR_RESALE"), "Current-format loading restores owned callbacks and resale restrictions without repricing.");
            mod.IsEnabled = false; paper.onActivateSlotItemFunc(paper, null, null);
            Assert(panel.Shows == 1, "Disabled-mod item callbacks cannot reopen paper windows.");
        }
        finally
        {
            ModHelper.FileOverrides.Remove("Data/story_items.csv");
            ModHelper.FileOverrides.Remove(EncryptedItemCatalog.CatalogPath);
            ModHelper.ClosePaper(ModConstants.ModId, "fixture_story_book");
            PlayerStore.ForbidLazyCreation = false; PlayerStore.Instance = null; HealthData.ReadingAllowed = true;
        }
        Console.WriteLine("PASS: story item catalog bindings, recipe work tooltips, no-resale metadata, native book routing, direct-reading guards and saved prices.");
    }

    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
}
