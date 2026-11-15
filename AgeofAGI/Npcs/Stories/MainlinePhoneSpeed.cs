using HarmonyLib;
using Febucci.UI.Core;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class MainlinePhoneSpeed
    {
        private static DialoguePhoneUIManager ownedUi;
        private static float originalClientSpeed;
        private static float originalPlayerSpeed;
        private static bool clientSpeedSaved;
        private static bool playerSpeedSaved;

        internal static void Apply()
        {
            var store = StoreUIManager.Instance;
            if (store != null) store.SetTypewriterSpeed();
        }

        internal static void OnSpeedSet(TypewriterCore writer, float value, float previousSpeed)
        {
            if (ownedUi != null)
            {
                if (!clientSpeedSaved && writer == ownedUi.clientBubble.typewriter)
                {
                    originalClientSpeed = previousSpeed;
                    clientSpeedSaved = true;
                }
                if (!playerSpeedSaved && writer == ownedUi.playerBubble.typewriter)
                {
                    originalPlayerSpeed = previousSpeed;
                    playerSpeedSaved = true;
                }
            }
            var store = StoreUIManager.Instance;
            if (store != null && writer == store.clientTypewriter) Apply(value);
        }

        private static void Apply(float speed)
        {
            var phone = PhoneUIManager.Instance;
            var ui = DialoguePhoneUIManager.Instance;
            var store = StoreUIManager.Instance;
            if (!Mainline.Ready || phone == null || !MainlinePhone.OwnContact(phone.currentPhoneClient))
            {
                Restore();
                return;
            }
            if (ui == null || store == null || store.clientTypewriter == null ||
                ui.clientBubble == null || ui.playerBubble == null ||
                ui.clientBubble.typewriter == null || ui.playerBubble.typewriter == null) return;

            if (ownedUi != ui)
            {
                Restore();
                ownedUi = ui;
            }
            // The native store already applies the option and locale multiplier.
            ui.clientBubble.typewriter.SetTypewriterSpeed(speed);
            ui.playerBubble.typewriter.SetTypewriterSpeed(speed);
        }

        internal static void Restore()
        {
            var ui = ownedUi;
            ownedUi = null;
            if (ui != null)
            {
                if (clientSpeedSaved && ui.clientBubble != null && ui.clientBubble.typewriter != null)
                    ui.clientBubble.typewriter.SetTypewriterSpeed(originalClientSpeed);
                if (playerSpeedSaved && ui.playerBubble != null && ui.playerBubble.typewriter != null)
                    ui.playerBubble.typewriter.SetTypewriterSpeed(originalPlayerSpeed);
            }
            clientSpeedSaved = playerSpeedSaved = false;
        }
    }

    [HarmonyPatch(typeof(DialoguePhoneUIManager), nameof(DialoguePhoneUIManager.DisplayClientText))]
    internal static class MainlinePhoneTextSpeedPatch
    {
        [HarmonyPrefix] internal static void Prefix() => MainlinePhoneSpeed.Apply();
    }

    [HarmonyPatch(typeof(DialoguePhoneUIManager), nameof(DialoguePhoneUIManager.DisplayerPlayerText))]
    internal static class MainlinePhonePlayerTextSpeedPatch
    {
        [HarmonyPrefix] internal static void Prefix() => MainlinePhoneSpeed.Apply();
    }

    [HarmonyPatch(typeof(TypewriterCore), nameof(TypewriterCore.SetTypewriterSpeed))]
    internal static class MainlinePhoneSettingSpeedPatch
    {
        [HarmonyPrefix] internal static void Prefix(TypewriterCore __instance, float value, float ___internalSpeed) =>
            MainlinePhoneSpeed.OnSpeedSet(__instance, value, ___internalSpeed);
    }

    [HarmonyPatch(typeof(PhoneUIManager), nameof(PhoneUIManager.OnPhoneDialogEnd))]
    internal static class MainlinePhoneSpeedCleanupPatch
    {
        [HarmonyPostfix] internal static void Postfix() => MainlinePhoneSpeed.Restore();
    }

    [HarmonyPatch(typeof(PhoneUIManager), nameof(PhoneUIManager.StopCall))]
    internal static class MainlinePhoneSpeedStopPatch
    {
        [HarmonyPostfix] internal static void Postfix() => MainlinePhoneSpeed.Restore();
    }
}
