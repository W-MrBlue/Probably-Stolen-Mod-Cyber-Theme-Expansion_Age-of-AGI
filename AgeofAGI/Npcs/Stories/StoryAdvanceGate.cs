using System;
using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    // Hold the native next edge at an explicit interaction boundary. Other
    // dialogue, typing, and the player's automatic/manual advance setting stay native.
    internal static class StoryAdvanceGate
    {
        private static StorySession session;
        private static Dialogue line;
        private static Func<StorySession, bool> condition;
        private static bool blocked;

        internal static void Wait(StorySession current, Dialogue tail, Func<StorySession, bool> canAdvance)
        {
            session = current;
            line = tail;
            condition = canAdvance;
            blocked = false;
        }

        internal static bool CanAdvance(Dialogue current)
        {
            if (session == null) return true;
            if (!session.Current)
            {
                Clear();
                return true;
            }
            if (!ReferenceEquals(current, line)) return true;
            if (condition(session))
            {
                Clear();
                return true;
            }
            blocked = true;
            return false;
        }

        internal static void Resume()
        {
            if (session == null) return;
            if (!session.Current) { Clear(); return; }
            var manager = DialogUIManager.Instance;
            if (blocked && manager != null && ReferenceEquals(manager.currentDialog, line) && condition(session))
                manager.ContinueConversation();
        }

        internal static void Clear()
        {
            session = null;
            line = null;
            condition = null;
            blocked = false;
        }
    }

    [HarmonyPatch(typeof(DialogUIManager), nameof(DialogUIManager.ContinueConversation))]
    internal static class StoryAdvanceGatePatch
    {
        [HarmonyPrefix] internal static bool Prefix(DialogUIManager __instance) => StoryAdvanceGate.CanAdvance(__instance.currentDialog);
    }
}
