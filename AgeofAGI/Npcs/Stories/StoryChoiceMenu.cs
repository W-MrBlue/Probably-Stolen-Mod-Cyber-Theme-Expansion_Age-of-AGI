using System;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class StoryChoiceMenu
    {
        private static ConditionalWeakTable<Dialogue, StorySession> owners = new ConditionalWeakTable<Dialogue, StorySession>();
        private static StorySession watchedSession;
        private static Dialogue watchedLine;
        private static Func<bool> refreshChoices;

        internal static void Register(Dialogue dialogue, StorySession session) => owners.Add(dialogue, session);

        // A menu is a waiting state, not a spoken line. Native SelectChoice
        // still controls the selected player's dummy and the following answer.
        internal static bool TryDisplay(DialogUIManager manager, Dialogue dialogue)
        {
            if (dialogue == null || !owners.TryGetValue(dialogue, out var owner)) return false;
            if (owner.Current && ReferenceEquals(manager.currentDialog, dialogue))
            {
                manager.HideBubbles();
                manager.DisplayChoice();
            }
            return true;
        }

        internal static void Watch(StorySession session, Dialogue line, Func<bool> refresh)
        {
            watchedSession = session;
            watchedLine = line;
            refreshChoices = refresh;
        }

        internal static void Refresh()
        {
            if (watchedSession == null) return;
            if (!watchedSession.Current)
            {
                watchedSession = null;
                watchedLine = null;
                refreshChoices = null;
                return;
            }
            var manager = DialogUIManager.Instance;
            if (manager == null || !ReferenceEquals(manager.currentDialog, watchedLine) || manager.IsLineStillDisplaying(watchedLine)) return;
            if (!refreshChoices()) return;
            manager.HideChoiceBubble();
            manager.DisplayChoice();
        }

        internal static void Clear()
        {
            owners = new ConditionalWeakTable<Dialogue, StorySession>();
            watchedSession = null;
            watchedLine = null;
            refreshChoices = null;
        }
    }

    [HarmonyPatch(typeof(DialogUIManager), nameof(DialogUIManager.DisplayClientText))]
    internal static class StoryChoiceMenuPatch
    {
        [HarmonyPrefix] internal static bool Prefix(DialogUIManager __instance, Dialogue dialogue) =>
            !StoryChoiceMenu.TryDisplay(__instance, dialogue);
    }
}
