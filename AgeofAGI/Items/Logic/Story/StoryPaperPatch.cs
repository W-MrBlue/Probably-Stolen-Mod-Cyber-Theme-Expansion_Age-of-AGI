using HarmonyLib;
using UnityEngine;

namespace AgeOfAgi.Items.Logic.Story
{
    [HarmonyPatch(typeof(PaperAssets), nameof(PaperAssets.Resolve))]
    internal static class StoryPaperPatch
    {
        [HarmonyPrefix] internal static bool Prefix(string key, ref Sprite __result)
        {
            if (key != ModConstants.ModId + ":ordinary_story_paper") return true;
            __result = PaperUIManager.Instance?.paperBack1;
            return false;
        }
    }
}
