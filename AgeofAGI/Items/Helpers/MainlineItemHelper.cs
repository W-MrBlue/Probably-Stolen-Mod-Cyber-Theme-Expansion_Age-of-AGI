using System;
using AgeOfAgi.Items.Definitions;
using AgeOfAgi.Items.Logic.Story;

namespace AgeOfAgi.Items.Helpers
{
    internal static class MainlineItemHelper
    {
        internal static void Init(GameItem item, Action<GameItem> audio, StoryItemDefinition definition)
        {
            audio(item);
            StoryItemPresentation.Bind(item, definition);
            item.onLoaded += loaded => StoryItemPresentation.Bind(loaded, definition);
        }
    }
}
