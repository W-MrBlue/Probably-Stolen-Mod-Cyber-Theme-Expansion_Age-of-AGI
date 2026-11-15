namespace AgeOfAgi.Items.Definitions
{
    internal sealed class StoryItemDefinition
    {
        internal readonly string ItemId, BookId, DetailKey;
        internal readonly float Work;

        internal StoryItemDefinition(string itemId, string bookId, string detailKey, float work)
        { ItemId = itemId; BookId = bookId; DetailKey = detailKey; Work = work; }
    }
}
