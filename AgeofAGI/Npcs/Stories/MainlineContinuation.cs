using System;
using System.Linq;
using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class MainlineContinuation
    {
        internal const string DriveId = ModConstants.ModId + ".suspicious_hard_drive";
        internal static readonly string[] KarinaDocuments = { "karina_record", "karina_report", "karina_call" };
        internal static bool NightProcessing;
        internal static bool Enabled => Mainline.Ready && Mainline.Catalog.Scripts.ContainsKey("y_pickup1") && PlayerStore.HasInstance;

        internal static void Tick()
        {
            if (!Enabled || StoreStation.Instance == null) return;
            var state = Mainline.Read();
            if (state.Has("y_pickup1_due") && MainlineDelivery.Owns(ModConstants.ModId + ".mysterious_data1"))
                Mainline.Schedule(Mainline.Prefix + "y_pickup1", state.Days["y_pickup1_due"]);
            Schedule("observations", "quorra_update_done", 1);
            Schedule("night_research", "observations_visit");
            Schedule("iso_open", "metadata_reported", 1);
            Schedule("y_pressure", "iso_revealed");
            Schedule("karina_open", "note_received");
            if (state.Due("night_metadata", Mainline.Day, 2))
                MainlineDelivery.Give("quorra_note", ModConstants.ModId + ".quorra_note");
            if (state.Has("karina_refused") && state.Has("safe_day_skipped") && !state.Has("bomb_triggered"))
                Mainline.Schedule(Mainline.Prefix + "night_rescue", state.Days["karina_refused"] + 2);
            // Existing saves may already have received the records directly.
            if (!state.Delivered.Contains("iso_communication0") && !state.PendingItems.ContainsKey("iso_communication0"))
                Schedule("quorra_courier", "quorra_route");
            if (state.Due("drive_karina", Mainline.Day, 2) && StoreOpen())
            {
                MainlineDelivery.Give("gift_brain", ModConstants.ModId + ".brain_server");
                for (int i = 0; i < 4; i++) MainlineDelivery.Give("gift_blood" + i, "blood_bag");
                MainlineDelivery.Give("gift_note", ModConstants.ModId + ".astar_gift_note");
            }
        }

        private static bool StoreOpen() => PlayerStore.Instance.storeState == PlayerStore.StoreState.OPEN;
        private static void Schedule(string visit, string flag, int delay = 2)
        {
            var state = Mainline.Read();
            if (state.Days.TryGetValue(flag, out int day)) Mainline.Schedule(Mainline.Prefix + visit, day + delay);
        }

        internal static bool DangerDay(MainlineState state, int day) => state.Days.TryGetValue("karina_refused", out int refused) && day == refused + 1;
        internal static bool RescueReady(MainlineState state) => state.Days.TryGetValue("karina_refused", out int day) &&
            state.Days.TryGetValue("rescue_called", out int call) && call == day &&
            state.Days.TryGetValue("drive_discarded", out int discarded) && discarded == day;
        internal static bool BlockSleep => Enabled && DangerDay(Mainline.Read(), Mainline.Day) && !RescueReady(Mainline.Read());
        internal static bool SkipMorning => Enabled && DangerDay(Mainline.Read(), Mainline.Day) && RescueReady(Mainline.Read()) && !Mainline.Has("danger_opened");

        internal static void BeginNight()
        {
            NightProcessing = true;
            if (!Enabled) return;
            var state = Mainline.Read();
            if (SkipMorning) Mainline.Mark("safe_day_skipped");
            if (!state.Days.TryGetValue("note_received", out int noteDay) || noteDay != Mainline.Day || state.Has("note_night_finished")) return;
            GameItem drive = EmporiumEntry.Instance.frontInvinvElement.childItems.FirstOrDefault(item => item.identifier == DriveId && GeneralHelper.IsItemOwned(item));
            if (drive != null && drive.MayRemove() && drive.MaxNumRemove() >= 1)
            {
                drive.Destroy();
                Mainline.Mark("drive_quorra");
            }
            Mainline.Mark("note_night_finished");
        }

        internal static void Opened()
        {
            if (!Enabled || !DangerDay(Mainline.Read(), Mainline.Day) || Mainline.Has("bomb_triggered")) return;
            Mainline.Mark("danger_opened");
            Mainline.Mark("bomb_triggered");
            PlayerStore.Instance.SetupRevBombing();
        }
    }

    // SetupRevBombing shares the vanilla ending. Only substitute its description
    // when this save triggered the ASTAR bombing on the refusal route.
    [HarmonyPatch(typeof(LocHelper), nameof(LocHelper.GetLocalizedMechanic))]
    internal static class MainlineBombDescriptionPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(string __0, ref string __result)
        {
            if (__0 != "mech_end_bombed_desc" || !MainlineContinuation.Enabled) return;
            var state = Mainline.Read();
            if (state.Has("bomb_triggered") && MainlineContinuation.DangerDay(state, Mainline.Day))
                __result = Mainline.Text("ml2_astar_bomb_desc");
        }
    }

    [HarmonyPatch(typeof(PlayerStore), nameof(PlayerStore.EndNight))]
    internal static class MainlineNightPatch
    {
        [HarmonyPrefix] internal static bool Prefix()
        {
            if (MainlineContinuation.BlockSleep) return false;
            MainlineContinuation.BeginNight();
            return true;
        }
        [HarmonyFinalizer] internal static void Finalizer() => MainlineContinuation.NightProcessing = false;
    }

    [HarmonyPatch(typeof(PlayerStore), nameof(PlayerStore.ClearTrash))]
    internal static class MainlineTrashPatch
    {
        [HarmonyPrefix] internal static void Prefix(out int[] __state)
        {
            __state = Array.Empty<int>();
            if (!MainlineContinuation.Enabled || !MainlineContinuation.NightProcessing || !Mainline.Has("karina_refused")) return;
            __state = GraphUtils.FindAllChildrenType<GameItem>(EmporiumEntry.Instance.trashcan)
                .Where(item => item.identifier == MainlineContinuation.DriveId && GeneralHelper.IsItemOwned(item))
                .Select(item => item.GetUniqueID()).ToArray();
        }
        [HarmonyPostfix] internal static void Postfix(int[] __state)
        {
            if (__state.Length > 0 && !PlayerStore.Instance.FindAllItem().Any(item => __state.Contains(item.uniqueId)))
                Mainline.Mark("drive_discarded");
        }
    }

    [HarmonyPatch(typeof(StoreShutterButton), nameof(StoreShutterButton.OnShutterDoorOpenMorning))]
    internal static class MainlineDangerOpenPatch
    {
        [HarmonyPrefix] internal static void Prefix() => MainlineContinuation.Opened();
    }

    [HarmonyPatch(typeof(StoreBedroll), nameof(StoreBedroll.OnClick))]
    internal static class MainlineBedrollPatch
    {
        [HarmonyPrefix] internal static bool Prefix()
        {
            if (MainlineContinuation.BlockSleep) return false;
            if (!MainlineContinuation.SkipMorning) return true;
            EndOfDayUIManager.Instance.OpenUI();
            return false;
        }
    }

    [HarmonyPatch(typeof(StoreBedroll), nameof(StoreBedroll.GetTooltip))]
    internal static class MainlineBedrollTooltipPatch
    {
        [HarmonyPrefix] internal static bool Prefix(ref string __result)
        {
            if (!MainlineContinuation.BlockSleep && !MainlineContinuation.SkipMorning) return true;
            __result = Mainline.Text(MainlineContinuation.BlockSleep ? "ml2_sleep_blocked" : "ml2_sleep_safe");
            return false;
        }
    }

    [HarmonyPatch(typeof(EndOfDayUIManager), nameof(EndOfDayUIManager.OpenUI))]
    internal static class MainlineSleepWindowPatch
    {
        [HarmonyPrefix] internal static bool Prefix() => !MainlineContinuation.BlockSleep;
    }
}
