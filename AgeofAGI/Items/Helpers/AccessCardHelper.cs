using System;

namespace AgeOfAgi.Items.Helpers
{
    internal static class AccessCardHelper
    {
        internal const string ItemId = ModConstants.ModId + ".invalid_accesscard";

        internal static void Init(GameItem item, Action<GameItem> initializeAudio)
        {
            initializeAudio(item);
            // The card occupies both cells even where its artwork has a transparent hole.
            item.SetShape(new GridShapeBuilder().SetData(new byte[] { 1, 1 }, 1));
        }
    }
}
