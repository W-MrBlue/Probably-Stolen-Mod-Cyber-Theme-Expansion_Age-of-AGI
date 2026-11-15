using AgeOfAgi.Items.Definitions;
using AgeOfAgi.Story;

namespace AgeOfAgi.Items.Logic.Story
{
    internal static class StoryItemPresentation
    {
        internal const string WorkTag = "AGE_OF_AGI_STORY_DECRYPT_WORK";

        internal static void Bind(GameItem item, StoryItemDefinition definition)
        {
            item.EnableTag("NOT_FOR_RESALE");
            item.EnableTag("IMPORTANT_TAG");
            if (definition.Work > 0) item.ModifyTag(WorkTag, tag => tag.Enable().SetFloat(definition.Work));
            if (definition.BookId.Length == 0 && definition.DetailKey.Length == 0) return;
            item.EnableTag("DOCUMENT");
            item.EnableTag("GUIDE_PAPER_TAG");
            item.mayActivateSlotItemFunc = (_, _, _) => CanRead();
            item.canActivateSlotItemFunc = (_, _, _) => CanRead();
            item.onActivateSlotItemFunc = (_, _, _) =>
            {
                if (!CanRead()) return;
                if (definition.BookId.Length > 0) ModHelper.OpenPaper(ModConstants.ModId, definition.BookId);
                else
                {
                    LoadedMod mod = ModLoader.Mods.Find(value => value.Manifest.ID == ModConstants.ModId && value.IsEnabled);
                    if (mod != null && mod.PaperSprites.TryGetValue(definition.DetailKey, out var detail) &&
                        mod.PaperSprites.TryGetValue(QuorraDocuments.CloseSpriteKey, out var close))
                        QuorraPhoneCard.Toggle(detail, close);
                }
            };
        }

        private static bool CanRead() => PlayerStore.HasInstance && HealthData.CanRead() &&
            ModLoader.Mods.Exists(mod => mod.Manifest.ID == ModConstants.ModId && mod.IsEnabled);

        internal static void Tooltip(RichTextBuilder builder, GameItem item)
        {
            if (builder != null && item != null && item.IsTag(WorkTag)) builder.AddLine(ModHelper.GetLocalized(ModConstants.ModId,
                "mainline_decrypt_work", item.GetTagReadonly(WorkTag).GetFloat()));
        }
    }
}
