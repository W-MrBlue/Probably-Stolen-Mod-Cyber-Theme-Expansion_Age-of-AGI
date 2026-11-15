using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    [HarmonyPatch(typeof(StoreEventManager), nameof(StoreEventManager.IsBlackoutEventActive))]
    internal static class MainlineBlackoutPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(StoreEventManager __instance, ref bool __result)
        {
            if (__result || !Mainline.Ready || !PlayerStore.HasInstance) return;
            // Native power consumers and exemptions keep using the ordinary blackout query.
            __result = __instance.IsEventActive(Mainline.AstarFailureEventId);
        }
    }
}
