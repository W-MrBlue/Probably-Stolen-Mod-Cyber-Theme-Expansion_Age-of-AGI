using System;
using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    internal static partial class MainlinePhone
    {
        private static string ExtraCallKey(MainlineState state, int day)
        {
            if (!MainlineContinuation.Enabled) return null;
            if (state.Due("drive_karina", day, 2) && !state.Has("quorra_farewell_done")) return "quorra_farewell";
            if (state.Due("metadata_obtained", day, 2) && !state.Has("metadata_reported")) return "metadata_report";
            if (state.Due("night_drive", day, 2) && !state.Has("quorra_update_done")) return "quorra_update";
            return null;
        }

        internal static void Incoming()
        {
            if (!MainlineContinuation.Enabled || PlayerStore.Instance.currentClientInstance != null ||
                PlayerStore.Instance.storeState != PlayerStore.StoreState.OPEN || PhoneUIManager.Instance == null ||
                PhoneUIManager.Instance.currentPhoneClient != null) return;
            string key = CallKey(false);
            if (key != "quorra_update" && key != "quorra_farewell") return;
            if (Mainline.Has("incoming_" + key)) return;
            PhoneUIManager.Instance.OpenUI();
            PhoneUIManager.Instance.AutoCall(QuorraNumber);
            if (PhoneUIManager.Instance.currentPhoneClient != null) Mainline.Mark("incoming_" + key);
        }

        private static Dialogue Chain(string key, Action complete)
        {
            Dialogue head = null, tail = null;
            foreach (var line in Mainline.Catalog.Scripts[key])
            {
                var next = new Dialogue();
                var last = ClientDialogueText.SetText(next, line.Speaker, Mainline.Text(line.TextKey));
                if (head == null) head = next;
                else tail.nextDialogue = next;
                tail = last;
            }
            tail.SetEndAction(complete);
            return head;
        }

        private static Dialogue Tail(Dialogue head)
        {
            while (head.nextDialogue != null) head = head.nextDialogue;
            return head;
        }

        private static Dialogue BuildFarewell(StorePhoneClient caller)
        {
            Action finish = () =>
            {
                if (!MainlineContinuation.Enabled || !ReferenceEquals(PhoneUIManager.Instance.currentPhoneClient, caller)) return;
                Mainline.Mark("quorra_farewell_done");
                PhoneUIManager.Instance.OnPhoneDialogEnd();
            };
            var head = Chain("quorra_farewell", null);
            var source = Chain("death_source", null);
            AddPhoneChoice(Tail(head), "ml2_death_tell", source);
            AddPhoneChoice(Tail(head), "ml2_death_hide", Chain("death_hidden", finish));
            AddPhoneChoice(Tail(source), "ml2_source_karina", Chain("death_karina", finish));
            AddPhoneChoice(Tail(source), "ml2_source_market", Chain("death_market", finish));
            return head;
        }

        private static void AddPhoneChoice(Dialogue tail, string key, Dialogue target)
        {
            var selection = new Dialogue().SetText("PLAYER", Mainline.Text(key)).SetDummy();
            selection.nextDialogue = target;
            tail.AddChoice(DirectoryMaster.Item("yes"), Mainline.Text(key), "", selection);
        }

        internal static bool NeedsRescueCall(MainlineState state, int day) =>
            state.Days.TryGetValue("karina_refused", out int refused) && refused == day && !state.Has("rescue_called");

        internal static void ExtendWild(Dialogue head)
        {
            if (!MainlineContinuation.Enabled || head == null) return;
            var state = Mainline.Read();
            string key = NeedsRescueCall(state, Mainline.Day)
                ? "rescue_call" : state.Due("y_pressure", Mainline.Day, 2) && !state.Has("wild_advice_done") ? "wild_advice" : null;
            if (key == null) return;
            var caller = PlayerStore.Instance.PhoneClientDict.TryGetValue(8376, out var contact) ? contact : null;
            if (caller == null) return;
            var next = Chain(key, () =>
            {
                if (!MainlineContinuation.Enabled || !ReferenceEquals(PhoneUIManager.Instance.currentPhoneClient, caller)) return;
                Mainline.Mark(key == "rescue_call" ? "rescue_called" : "wild_advice_done");
                PhoneUIManager.Instance.OnPhoneDialogEnd();
            });
            AddPhoneChoice(Tail(head), key == "rescue_call" ? "ml2_transfer" : "ml2_continue", next);
        }
    }

    [HarmonyPatch(typeof(PhoneDialogList), nameof(PhoneDialogList.PhoneWild))]
    internal static class MainlineWildPhonePatch
    {
        [HarmonyPostfix] internal static void Postfix(Dialogue __result) => MainlinePhone.ExtendWild(__result);
    }
}
