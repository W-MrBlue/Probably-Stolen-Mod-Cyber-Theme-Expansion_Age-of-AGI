using System;
using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    internal static partial class MainlinePhone
    {
        internal const long QuorraNumber = 8891;
        internal const long YNumber = 6323;
        private const string QuorraId = Mainline.Prefix + "quorra_phone";
        private const string YId = Mainline.Prefix + "y_phone";

        internal static void Register()
        {
            PhoneClientList.DialogFuncs[QuorraId] = client => Build(client, false);
            PhoneClientList.DialogFuncs[YId] = client => Build(client, true);
        }

        internal static string CallKey(bool y)
        {
            var state = Mainline.Read();
            int day = Mainline.Day;
            if (y)
            {
                if (state.Has("y_second")) return !MainlineContinuation.Enabled
                    ? (state.Has("y_decrypted1") ? null : "y_progress")
                    : state.Has("y_reported1") ? null : !state.Has("y_decrypted1") ? "y_progress" :
                        state.Due("y_decrypted1", day, 2) ? "y_report1" : null;
                if (!state.Has("y_first") || state.Has("y_reported")) return null;
                if (!state.Has("y_decrypted")) return "y_progress";
                return "y_report";
            }
            string continuation = ExtraCallKey(state, day);
            if (continuation != null) return continuation;
            if (!state.Has("first_identity")) return state.Due("first_visit", day) ? "identity_first" : null;
            if (state.Has("investigation_started") && !state.Has("decryption_reported"))
            {
                if (!state.Has("evidence_complete")) return "quorra_progress";
                return "quorra_report";
            }
            if (!state.Has("identity") && !state.Has("investigation_visit_started") && state.Due("guide", day)) return "identity_second";
            return null;
        }

        internal static void Refresh()
        {
            if (!Mainline.Ready || !PlayerStore.HasInstance) return;
            var state = Mainline.Read();
            RefreshContact(QuorraNumber, QuorraId, state.Has("first_visit"), false);
            RefreshContact(YNumber, YId, state.Has("y_first"), true);
        }

        private static void RefreshContact(long number, string id, bool unlocked, bool y)
        {
            if (!unlocked) return;
            var contacts = PlayerStore.Instance.PhoneClientDict;
            if (!contacts.TryGetValue(number, out var contact))
            {
                contact = new StorePhoneClient { dialogFuncId = id };
                contacts.Add(number, contact);
            }
            if (contact.dialogFuncId != id) throw new InvalidOperationException("Story phone number already belongs to another contact: " + number);
            contact.displayName = Mainline.Text(y ? "ml_y_contact" : "npc_quorra_name");
            contact.phoneState = CallKey(y) == null ? StorePhoneClient.PhoneState.NotResponding : StorePhoneClient.PhoneState.Regular;
            contact.alias.Clear();
            contact.alias.Add(y ? Mainline.Prefix + "y_first" : QuorraStoryClient.ClientId);
            foreach (string visit in y ? new[] { "y_pickup", "y_second" } : new[] { "supplies", "guide_visit", "investigation", "mentor" })
                contact.alias.Add(Mainline.Prefix + visit);
        }

        private static Dialogue Build(StorePhoneClient caller, bool y)
        {
            string key = CallKey(y);
            if (key == "quorra_farewell") return BuildFarewell(caller);
            if (key == null) return new Dialogue().SetText("CLIENT", "...").SetEndAction(() => PhoneUIManager.Instance.OnPhoneDialogEnd());
            Dialogue head = null, tail = null;
            bool report = key == "quorra_report" || key == "y_report" || key == "y_report1" || key == "metadata_report";
            bool query = report || key == "quorra_progress" || key == "y_progress";
            foreach (var line in Mainline.Catalog.Scripts[key])
            {
                var next = new Dialogue();
                var last = ClientDialogueText.SetText(next, line.Speaker, Mainline.Text(line.TextKey));
                if (head == null) head = next;
                else tail.nextDialogue = next;
                tail = last;
            }
            if (query)
            {
                Dialogue reply = head.nextDialogue;
                head.nextDialogue = null;
                var selection = new Dialogue().SetText("PLAYER", Mainline.Text(report ? "ml_phone_settle" : "ml_phone_progress")).SetDummy();
                selection.nextDialogue = reply;
                head.AddChoice(DirectoryMaster.Item("yes"), Mainline.Text(report ? "ml_phone_settle" : "ml_phone_progress"), "", selection);
            }
            tail.SetEndAction(() =>
            {
                if (!Mainline.Ready || !ReferenceEquals(PhoneUIManager.Instance.currentPhoneClient, caller)) return;
                if (CallKey(y) == key)
                {
                    switch (key)
                    {
                        case "identity_first": Mainline.Mark("first_identity"); break;
                        case "identity_second":
                            Mainline.Mark("identity");
                            Mainline.MarkAt("formal_card_due", Mainline.Day + 1);
                            break;
                        case "quorra_report":
                            Mainline.Mark("decryption_reported");
                            Mainline.MarkAt("mentor_due", Mainline.Day + 1);
                            break;
                        case "y_report":
                            Mainline.Mark("y_reported");
                            Mainline.MarkAt("y_pickup_due", Mainline.Day + 1);
                            break;
                        case "y_report1":
                            Mainline.Mark("y_reported1");
                            Mainline.MarkAt("y_pickup1_due", Mainline.Day + 1);
                            break;
                        case "metadata_report": Mainline.Mark("metadata_reported"); break;
                        case "quorra_update": Mainline.Mark("quorra_update_done"); break;
                    }
                }
                PhoneUIManager.Instance.OnPhoneDialogEnd();
                Mainline.Tick();
            });
            return head;
        }

        internal static bool OwnContact(StorePhoneClient client) => client != null && (client.dialogFuncId == QuorraId || client.dialogFuncId == YId);

        internal static void Shutdown()
        {
            MainlinePhoneSpeed.Restore();
            PhoneClientList.DialogFuncs.Remove(QuorraId);
            PhoneClientList.DialogFuncs.Remove(YId);
            if (!PlayerStore.HasInstance) return;
            if (PhoneUIManager.Instance != null && OwnContact(PhoneUIManager.Instance.currentPhoneClient)) PhoneUIManager.Instance.CloseUI();
            foreach (long number in new[] { QuorraNumber, YNumber })
                if (PlayerStore.Instance.PhoneClientDict.TryGetValue(number, out var contact) && OwnContact(contact))
                    contact.phoneState = StorePhoneClient.PhoneState.NotResponding;
        }
    }

    [HarmonyPatch(typeof(PhoneUIManager), nameof(PhoneUIManager.HandleCall))]
    internal static class MainlineCallPatch
    {
        [HarmonyPrefix] internal static void Prefix(long currentNumber)
        {
            if (!Mainline.Ready || !PlayerStore.HasInstance ||
                !PlayerStore.Instance.PhoneClientDict.TryGetValue(currentNumber, out var contact) || !MainlinePhone.OwnContact(contact)) return;
            Mainline.Tick();
            contact.dialedBefore = true;
        }
    }

    [HarmonyPatch(typeof(PhoneUIManager), nameof(PhoneUIManager.AutoCall))]
    internal static class MainlineQuickCallPatch
    {
        [HarmonyPrefix] internal static void Prefix(long number) => MainlineCallPatch.Prefix(number);
    }

    [HarmonyPatch(typeof(StorePhoneClient), nameof(StorePhoneClient.ShownInPhoneBook))]
    internal static class MainlineContactVisibilityPatch
    {
        [HarmonyPrefix] internal static bool Prefix(StorePhoneClient __instance, ref bool __result)
        {
            if (!Mainline.Ready || !MainlinePhone.OwnContact(__instance)) return true;
            __result = __instance.dialedBefore;
            return false;
        }
    }

    [HarmonyPatch(typeof(StorePhoneClient), nameof(StorePhoneClient.GetLocalizedDisplayName))]
    internal static class MainlineContactNamePatch
    {
        [HarmonyPrefix] internal static bool Prefix(StorePhoneClient __instance, ref string __result)
        {
            if (!Mainline.Ready || !MainlinePhone.OwnContact(__instance)) return true;
            __result = __instance.displayName;
            return false;
        }
    }
}
