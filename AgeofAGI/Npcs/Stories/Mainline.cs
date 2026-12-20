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
        internal const string YFirstDebugActionName = "召唤Y首次来访（队首）";
        internal static MainlineCatalog Catalog;
        private static bool enabled, ticking;
        private static ModLog log;
        internal static bool Ready => enabled && Catalog != null;
        internal static int Day => StoreStation.Instance.dayCounter;
        private static Dictionary<string, StoryDefinition> definitions;
        private static readonly Dictionary<PaperUI, (PlayerStore Owner, string Flag)> observationPapers =
            new Dictionary<PaperUI, (PlayerStore Owner, string Flag)>();

        internal static void Enable(ModLog value)
        {
            log = value;
            enabled = true;
            Items.Logic.Story.StoryItemProtection.Enabled = true;
            Items.Logic.Story.StoryItemProtection.DiscardException = CanDiscardTaskDrive;
            ModHook.OnNetworkUpgradeUnlocked += Unlock;
            ModHook.OnGameLoadedLate += Loaded;
            ModHook.OnShutterOpenedLate += Restore;
            ModHook.OnGenerateCustomerVeryEarly += BeforeCustomers;
            ModHook.OnGenerateCustomerVeryLate += AfterCustomers;
            ServerProduction.BatchDelivered += Obtained;
            StoryDirector.Completed += StoryCompleted;
            ModHook.OnPaperOpened += PaperOpened;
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

        private static bool CanDiscardTaskDrive(GameItem item)
        {
            if (!Ready || !PlayerStore.HasInstance || StoreStation.Instance == null ||
                item.identifier != MainlineContinuation.DriveId || !GeneralHelper.IsItemOwned(item)) return false;
            var state = Read();
            return state.Days.TryGetValue("karina_refused", out int refused) && refused == Day &&
                state.Days.TryGetValue("rescue_called", out int called) && called == Day;
        }

        internal static bool ObservationDocumentsRead
        {
            get
            {
                var state = Read();
                return state.Has("iso_observations_read") && state.Has("iso_meeting_read") &&
                    !observationPapers.Values.Any(value => ReferenceEquals(value.Owner, PlayerStore.Instance));
            }
        }

        private static void PaperOpened(string bookId, PaperUI paper)
        {
            if (!Ready || !PlayerStore.HasInstance || StoreStation.Instance == null || paper == null) return;
            string flag;
            if (bookId == ModConstants.ModId + ":iso_observations") flag = "iso_observations_read";
            else if (bookId == ModConstants.ModId + ":iso_meeting") flag = "iso_meeting_read";
            else return;
            if (observationPapers.ContainsKey(paper)) return;
            observationPapers.Add(paper, (PlayerStore.Instance, flag));
            paper.Closed += ObservationPaperClosed;
        }

        private static void ObservationPaperClosed(PaperUI paper)
        {
            if (!observationPapers.TryGetValue(paper, out var tracked)) return;
            paper.Closed -= ObservationPaperClosed;
            observationPapers.Remove(paper);
            if (!Ready || !PlayerStore.HasInstance || StoreStation.Instance == null ||
                !ReferenceEquals(PlayerStore.Instance, tracked.Owner)) return;
            Mark(tracked.Flag);
            StoryAdvanceGate.Resume();
        }

        internal static bool QueueYFirstDebug() => QueueVisitDebug(Prefix + "y_first");

        internal static bool QueueVisitDebug(string id)
        {
            if (!Ready || !StoryDirector.Enabled || !PlayerStore.HasInstance ||
                PlayerStore.Instance.storeClientManager == null || StoreStation.Instance == null)
            {
                log?.Warning("召唤主线来访需要先进入游戏并启用主线。");
                return false;
            }
            Func<StoreClient> create;
            bool completed;
            if (id == Prefix + "scavenger")
            {
                create = MainlineStories.Scavenger;
                completed = Has("scavenger");
            }
            else if (definitions.TryGetValue(id, out var definition))
            {
                // Bypass dates and visit prerequisites, retaining the saved node and real callbacks.
                create = () => StoryDirector.Create(definition);
                completed = StoryDirector.Read(id).CompletedDay >= 0 ||
                    (id == Prefix + "y_first" && Has("y_first"));
            }
            else
            {
                log?.Warning("未找到主线来访：" + id);
                return false;
            }
            return QueueDebugClient(id, completed, create);
        }

        internal static bool QueueWorldVisitorDebug(string visitorId)
        {
            if (!Ready || !PlayerStore.HasInstance || PlayerStore.Instance.storeClientManager == null || StoreStation.Instance == null)
            {
                log?.Warning("召唤新闻话题访客需要先进入游戏并启用主线。");
                return false;
            }
            var visit = Catalog.Visitors.FirstOrDefault(value => value.Id == visitorId);
            if (visit == null)
            {
                log?.Warning("未找到新闻话题访客：" + visitorId);
                return false;
            }
            string key = visit.Id + "_" + Day;
            string id = Prefix + key;
            return QueueDebugClient(id, Has(key), () =>
            {
                var client = MainlineStories.WorldVisitor(visit);
                client.identifier = id;
                client.OnDismiss += () => { if (Ready) Mark(key); };
                return client;
            });
        }

        private static bool QueueDebugClient(string id, bool completed, Func<StoreClient> create)
        {
            var manager = PlayerStore.Instance.storeClientManager;
            if (completed ||
                PlayerStore.Instance.currentClientInstance?.GetClientBlueprint()?.identifier == id ||
                manager.clientStack.Any(client => client?.identifier == id && client.sourceModId == ModConstants.ModId))
            {
                log?.Warning("该来访已完成或已在当前/等待队列中：" + id);
                return false;
            }
            manager.AddNextClient(create());
            log?.Log("主线来访已加入队首：" + id + "；当前客人离场后接待，交付仍需对应剧情物品。");
            return true;
        }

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
        private static void Loaded()
        {
            if (!Ready || !PlayerStore.HasInstance || StoreStation.Instance == null) return;
            var state = Read();
            // A full counter could leave the retired blank letter queued in an older save.
            if (state.PendingItems.Remove("quorra_letter")) Save(state);
            if (state.UnlockDay < 0 && (ModHelper.IsNetworkUpgradeUnlocked(ElectronicsTrader.UpgradeId) ||
                ModHelper.IsNetworkUpgradeUnlocked(NightShiftClient.UpgradeId)))
            {
                state.UnlockDay = Day;
                Save(state);
            }
            Restore();
        }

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
                MainlineContinuation.Tick();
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

        internal static void Schedule(string id, int due)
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
                if (product.identifier == ModConstants.ModId + ".iso_metadata") Mark("metadata_obtained");
            }
            var state = Read();
            if (state.Has("evidence_transfer") && state.Has("evidence_reappointment"))
                MarkAt("evidence_complete", Math.Max(state.Days["evidence_transfer"], state.Days["evidence_reappointment"]));
            MainlinePhone.Refresh();
            MainlineContinuation.Tick();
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
            Items.Logic.Story.StoryItemProtection.Enabled = false;
            Items.Logic.Story.StoryItemProtection.DiscardException = null;
            ModHook.OnNetworkUpgradeUnlocked -= Unlock;
            ModHook.OnGameLoadedLate -= Loaded;
            ModHook.OnShutterOpenedLate -= Restore;
            ModHook.OnGenerateCustomerVeryEarly -= BeforeCustomers;
            ModHook.OnGenerateCustomerVeryLate -= AfterCustomers;
            ServerProduction.BatchDelivered -= Obtained;
            StoryDirector.Completed -= StoryCompleted;
            ModHook.OnPaperOpened -= PaperOpened;
            foreach (var paper in observationPapers.Keys) paper.Closed -= ObservationPaperClosed;
            observationPapers.Clear();
            StoryAdvanceGate.Clear();
            StoryChoiceMenu.Clear();
            ModHook.OnCreateTooltipLate -= Items.Logic.Story.StoryItemPresentation.Tooltip;
            MainlinePhone.Shutdown();
            MainlineStories.ClearOffer();
            MainlineContinuation.NightProcessing = false;
            if (Catalog != null && Catalog.Scripts.ContainsKey("y_pickup1"))
            {
                foreach (string book in MainlineContinuation.KarinaDocuments)
                    ModHelper.ClosePaper(ModConstants.ModId, book);
                foreach (string book in new[] { "iso_observations", "iso_meeting", "iso_proposal", "iso_metadata", "quorra_note", "astar_gift_note" })
                    ModHelper.ClosePaper(ModConstants.ModId, book);
                for (int i = 0; i < 7; i++) ModHelper.ClosePaper(ModConstants.ModId, "iso_communication" + i);
            }
            foreach (string book in new[] { "server_guide", "ai_research_guide", "doctor_transfer_cancelled", "doctor_reappointed" })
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
            StoryAdvanceGate.Resume();
            StoryChoiceMenu.Refresh();
            MainlinePhone.Incoming();
        }
    }
}
