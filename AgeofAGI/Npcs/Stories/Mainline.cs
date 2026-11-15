using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfAgi.Items.Logic.Server;
using Newtonsoft.Json;
using HarmonyLib;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class Mainline
    {
        private const string StateKey = "mainline";
        internal const string Prefix = ModConstants.ModId + ".story_";
        internal const string AstarFailureEventId = Prefix + "news_life_support";
        internal static MainlineCatalog Catalog;
        private static bool enabled, ticking;
        private static ModLog log;
        internal static bool Ready => enabled && Catalog != null;
        internal static int Day => StoreStation.Instance.dayCounter;
        private static Dictionary<string, StoryDefinition> definitions;

        internal static void Enable(ModLog value)
        {
            log = value;
            enabled = true;
            ModHook.OnNetworkUpgradeUnlocked += Unlock;
            ModHook.OnGameLoadedLate += Restore;
            ModHook.OnShutterOpenedLate += Restore;
            ModHook.OnGenerateCustomerVeryEarly += BeforeCustomers;
            ModHook.OnGenerateCustomerVeryLate += AfterCustomers;
            ServerProduction.BatchDelivered += Obtained;
            StoryDirector.Completed += StoryCompleted;
            ModHook.OnCreateTooltipLate += Items.Logic.Story.StoryItemPresentation.Tooltip;
        }

        internal static void Configure()
        {
            Catalog = MainlineCatalog.Load();
            definitions = MainlineStories.Definitions().ToDictionary(story => story.Id);
            StoryDirector.Enable(log, definitions.Values.ToArray());
            MainlinePhone.Register();
        }

        internal static MainlineState Read()
        {
            string json = ModHelper.GetModData(ModConstants.ModId, StateKey);
            return string.IsNullOrEmpty(json) ? new MainlineState() :
                JsonConvert.DeserializeObject<MainlineState>(json) ?? throw new InvalidOperationException("Mainline state is null.");
        }

        internal static void Save(MainlineState state) => ModHelper.SetModData(ModConstants.ModId, StateKey, JsonConvert.SerializeObject(state));
        internal static void Mark(string flag) { var state = Read(); state.Mark(flag, Day); Save(state); }
        internal static bool Has(string flag) => Read().Has(flag);

        private static void Unlock(string id)
        {
            if (!enabled || !PlayerStore.HasInstance || StoreStation.Instance == null) return;
            if (id == NightShiftClient.UpgradeId) { Tick(); return; }
            if (id != ElectronicsTrader.UpgradeId) return;
            var state = Read();
            if (state.UnlockDay >= 0) return;
            state.UnlockDay = Day;
            Save(state);
        }

        private static void BeforeCustomers(StoreClientManager manager) => Tick();
        private static void StoryCompleted(string id, int day) => Tick();
        private static void AfterCustomers(StoreClientManager manager) { Tick(); QueueVisitors(manager); }
        private static void Restore()
        {
            Tick();
            if (Ready && PlayerStore.HasInstance) QueueVisitors(PlayerStore.Instance.storeClientManager);
        }

        internal static void Tick()
        {
            if (!Ready || ticking || !PlayerStore.HasInstance || StoreStation.Instance == null) return;
            ticking = true;
            try
            {
                var state = Read();
                if (state.UnlockDay < 0) return;
                int relativeDay = state.StoryDay(Day);
                foreach (var news in Catalog.News.Where(news => news.Day > 0 && news.Day <= relativeDay)) Publish(news.Id);
                if (StoryDirector.Read(QuorraStoryClient.ClientId).Outcome == "protected")
                    MarkAt("first_visit", StoryDirector.Read(QuorraStoryClient.ClientId).CompletedDay);
                state = Read();
                if (state.Due("guide", Day, 2) && relativeDay >= 20 && !state.Has("poison_news"))
                { Publish("poison"); Mark("poison_news"); }
                if (state.Has("formal_card_due") && Day >= state.Days["formal_card_due"])
                    MainlineDelivery.Give("formal_card", ModConstants.ModId + ".quorra_formal_card");
                Schedule(QuorraStoryClient.ClientId, state.UnlockDay + 13);
                ScheduleAfter("supplies", "first_identity", 1);
                if (state.Has("supplies") && ModHelper.IsNetworkUpgradeUnlocked(NightShiftClient.UpgradeId))
                { Mark("guide_eligible"); ScheduleAfter("guide_visit", "guide_eligible"); }
                ScheduleAfter("investigation", "poison_news");
                if (state.Has("mentor_due") && Day >= state.Days["mentor_due"])
                { Publish("upper_visit"); Schedule(Prefix + "mentor", state.Days["mentor_due"]); }
                ScheduleAfter("y_first", "investigation_complete", 1);
                if (state.Has("y_pickup_due") && MainlineDelivery.Owns(ModConstants.ModId + ".mysterious_data0"))
                    Schedule(Prefix + "y_pickup", state.Days["y_pickup_due"]);
                ScheduleAfter("y_second", "y_complete");
                MainlineDelivery.Retry();
                MainlinePhone.Refresh();
                StoryDirector.QueueDueVisits();
            }
            finally { ticking = false; }
        }

        internal static void MarkAt(string flag, int day)
        {
            var state = Read();
            if (state.Mark(flag, day)) Save(state);
        }

        private static void ScheduleAfter(string visit, string prerequisite, int delay = 0)
        {
            var state = Read();
            if (state.Days.TryGetValue(prerequisite, out int day)) Schedule(Prefix + visit, day + delay);
        }

        private static void Schedule(string id, int due)
        {
            if (Day < due || !definitions.TryGetValue(id, out var definition)) return;
            StoryState state = StoryDirector.Read(id);
            if (state.TriggerDay >= 0 || state.CompletedDay >= 0) return;
            state.Arm(due - definition.DelayDays);
            StoryDirector.Save(id, state);
        }

        internal static void Obtained(IReadOnlyList<GameItem> products)
        {
            if (!Ready || !PlayerStore.HasInstance) return;
            foreach (var product in products)
            {
                if (product.identifier == ModConstants.ModId + ".doctor_transfer_cancelled") Mark("evidence_transfer");
                if (product.identifier == ModConstants.ModId + ".doctor_reappointed") Mark("evidence_reappointment");
                if (product.identifier == ModConstants.ModId + ".mysterious_data0") Mark("y_decrypted");
                if (product.identifier == ModConstants.ModId + ".mysterious_data1") Mark("y_decrypted1");
            }
            var state = Read();
            if (state.Has("evidence_transfer") && state.Has("evidence_reappointment"))
                MarkAt("evidence_complete", Math.Max(state.Days["evidence_transfer"], state.Days["evidence_reappointment"]));
            MainlinePhone.Refresh();
        }

        private static void Publish(string id)
        {
            var state = Read();
            if (state.Published.Contains(id)) return;
            var spec = Catalog.News.Single(news => news.Id == id);
            var eventType = StoreEvent.EventType.COSMETIC;
            if (id == "life_support") eventType = StoreEvent.EventType.THREAT;
            else if (spec.Modifiers.Values.Any(value => value != 0)) eventType = StoreEvent.EventType.NORMALE;
            var news = new StoreEvent
            {
                identifier = Prefix + "news_" + id, newsName = Text(spec.TitleKey),
                displayName = Text(spec.ShortNameKey.Length > 0 ? spec.ShortNameKey : spec.TitleKey),
                newsDescription = Text(spec.BodyKey), duration = spec.Duration, importance = 9,
                eventType = eventType,
                eventArea = StoreEvent.EventArea.ALL, IsPriority = true
            };
            foreach (var modifier in spec.Modifiers)
                news.negociationDatas.Add(new NegociationData(modifier.Key, modifier.Value, news.newsName, news.displayName));
            StoreStation.Instance.storeEventManager.ActivateEvent(news, force: true);
            state.Published.Add(id);
            Save(state);
            if (news.identifier == AstarFailureEventId) StoreStation.Instance.storeEventManager.CheckBlackOutEvent();
        }

        private static void QueueVisitors(StoreClientManager manager)
        {
            if (!Ready || manager == null || !PlayerStore.HasInstance || Read().UnlockDay < 0) return;
            int relative = Read().StoryDay(Day);
            var visits = Catalog.Visitors.Where(visit => relative >= visit.FromDay && relative <= visit.ThroughDay).ToArray();
            foreach (var visit in visits.AsEnumerable().Reverse())
            {
                string key = visit.Id + "_" + Day;
                string id = Prefix + key;
                if (Read().Has(key) || manager.clientStack.Any(client => client.identifier == id) ||
                    PlayerStore.Instance.currentClientInstance?.GetClientBlueprint()?.identifier == id) continue;
                var client = MainlineStories.WorldVisitor(visit);
                client.identifier = id;
                client.OnDismiss += () => { if (Ready) Mark(key); };
                manager.AddNextClient(client);
            }
            if (relative >= 7 && !Read().Has("scavenger") &&
                !manager.clientStack.Any(client => client.identifier == Prefix + "scavenger") &&
                PlayerStore.Instance.currentClientInstance?.GetClientBlueprint()?.identifier != Prefix + "scavenger")
                manager.AddNextClient(MainlineStories.Scavenger());
        }

        internal static string Text(string key) => ModHelper.GetLocalized(ModConstants.ModId, key);

        internal static void Shutdown()
        {
            enabled = false;
            ModHook.OnNetworkUpgradeUnlocked -= Unlock;
            ModHook.OnGameLoadedLate -= Restore;
            ModHook.OnShutterOpenedLate -= Restore;
            ModHook.OnGenerateCustomerVeryEarly -= BeforeCustomers;
            ModHook.OnGenerateCustomerVeryLate -= AfterCustomers;
            ServerProduction.BatchDelivered -= Obtained;
            StoryDirector.Completed -= StoryCompleted;
            ModHook.OnCreateTooltipLate -= Items.Logic.Story.StoryItemPresentation.Tooltip;
            MainlinePhone.Shutdown();
            MainlineStories.ClearOffer();
            foreach (string book in new[] { "suspicious_notebook", "ai_research_guide", "doctor_transfer_cancelled", "doctor_reappointed" })
                ModHelper.ClosePaper(ModConstants.ModId, book);
            if (PlayerStore.HasInstance)
            {
                PlayerStore.Instance.storeClientManager?.clientStack.RemoveAll(client => client.sourceModId == ModConstants.ModId && client.identifier.StartsWith(Prefix, StringComparison.Ordinal));
                var current = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint();
                if (current?.sourceModId == ModConstants.ModId && current.identifier.StartsWith(Prefix, StringComparison.Ordinal))
                    PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
            }
            Catalog = null;
        }
    }

    [HarmonyPatch(typeof(StoreEventManager), nameof(StoreEventManager.OnDayStart))]
    internal static class MainlineMorningPatch
    {
        [HarmonyPostfix] internal static void Postfix() => Mainline.Tick();
    }

    [HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.OneSecPrefixFunction))]
    internal static class MainlineDeliveryPulsePatch
    {
        [HarmonyPostfix] internal static void Postfix()
        {
            if (!Mainline.Ready || !PlayerStore.HasInstance) return;
            MainlineDelivery.Retry();
            MainlineStories.RetryOffer();
        }
    }
}
