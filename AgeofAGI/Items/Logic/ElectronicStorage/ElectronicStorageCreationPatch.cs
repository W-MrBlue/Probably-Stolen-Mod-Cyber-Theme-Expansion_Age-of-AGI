using HarmonyLib;

namespace AgeOfAgi.Items.Logic.ElectronicStorage
{
    [HarmonyPatch(typeof(DirectoryMaster), nameof(DirectoryMaster.Item), new[] { typeof(string), typeof(bool) })]
    internal static class ElectronicStorageCreationPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(GameItem __result) => ElectronicStorageRuntime.CompleteCreation(__result);
    }
}
