using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfAgi;
using AgeOfAgi.Items;
using AgeOfAgi.Npcs;
using AgeOfAgi.Npcs.Stories;
using AgeOfAgi.Items.Logic.NetworkSwitch;

internal static class MainlineChecks
{
    internal static void Run(IReadOnlyList<ItemDefinition> items)
    {
        var mod = Program.PrepareLoadedMod(items);
        var lifecycle = new AgeOfAgiMod();
        lifecycle.Init(mod.Manifest);
        lifecycle.OnEnable();
        var directory = new ModItemDirectory();
        ModHook.RaiseItemDirectoryInit(directory);
        foreach (string id in new[] { "ai_research_guide", "quorra_formal_card", "astar_encrypted_log", "doctor_transfer_cancelled",
            "doctor_reappointed", "mysterious_encrypted_data0", "mysterious_data0", "mysterious_encrypted_data1", "y_disguise_card" })
        {
            string itemId = ModConstants.ModId + "." + id;
            directory.Add(itemId, () => new GameItem { Id = itemId });
        }
        directory.Add("yes", () => new GameItem { Id = "yes" });
        directory.Add("energy_credit", () =>
        {
            var battery = new GameItem { Id = "energy_credit" };
            battery.EnableTag("power_source_item");
            return battery;
        });
        PlayerStore.Instance = new PlayerStore();
        EmporiumEntry.Instance = new EmporiumEntry();
        StoreUIManager.Instance = new StoreUIManager();
        try
        {
            var state = new MainlineState { UnlockDay = 37 };
            Assert(state.StoryDay(37) == 0 && state.StoryDay(38) == 1 && state.StoryDay(50) == 13,
                "Story dates are relative to the purchase day; the following day is story day one.");
            state.Mark("condition", 61);
            Assert(!state.Due("condition", 60) && state.Due("condition", 61) && !state.Due("condition", 61, 1) && state.Due("condition", 62, 1) &&
                !state.Due("condition", 64, 4) && state.Due("condition", 65, 4) && !state.Due("missing", 99),
                "Zero delay opens on T, and ordinary event delays open exactly at T plus their configured value.");
            Assert(!state.Mark("condition", 99) && state.Days["condition"] == 61, "Repeated observations cannot move the first occurrence.");

            StoreStation.Instance.dayCounter = 37;
            var failureSpec = Mainline.Catalog.News.Single(news => news.Id == "life_support");
            failureSpec.Day = 1;
            failureSpec.Duration = 2;
            failureSpec.ShortNameKey = "fixture_failure_short";
            failureSpec.Modifiers.Add("WATER", 17);
            ModHook.RaiseUpgradeUnlocked(ElectronicsTrader.UpgradeId);
            StoreStation.Instance.dayCounter = 38;
            ModHook.RaiseUpgradeUnlocked(ElectronicsTrader.UpgradeId);
            Assert(Mainline.Read().UnlockDay == 37, "Unlock retries preserve the recorded epoch.");
            CheckAstarFailureEvent(failureSpec);
            CheckNewsOnlyReportsAndAftermath();
            CheckNewsTopicBuyers();
            CheckStaggeredNewsVisitors();
            Mainline.Mark("scavenger");
            StoryDirector.Save(QuorraStoryClient.ClientId, new StoryState { Outcome = "protected", CompletedDay = 50 });
            StoreStation.Instance.dayCounter = 50;
            Mainline.Tick();
            Assert(MainlinePhone.CallKey(false) == "identity_first", "The first identity call opens on the completed first visit's actual day.");
            Assert(!ShownContact(MainlinePhone.QuorraNumber), "An unlocked, callable Quorra contact stays out of quick dial before its first call.");
            CheckPhoneSpeed();
            FinishCall(false);
            Assert(Mainline.Has("first_identity") && MainlinePhone.CallKey(false) == null, "Completing the call records it once and closes that phone branch.");
            Assert(ShownContact(MainlinePhone.QuorraNumber) &&
                PlayerStore.Instance.PhoneClientDict[MainlinePhone.QuorraNumber].phoneState == StorePhoneClient.PhoneState.NotResponding,
                "A previously dialed Quorra remains in quick dial even while no story call is available.");
            Assert(!PlayerStore.Instance.storeClientManager.clientStack.Any(client => client.identifier == Mainline.Prefix + "supplies"),
                "The first identity phone call cannot unlock its follow-up visit on the call day.");
            StoreStation.Instance.dayCounter = 51; Mainline.Tick();
            AssertQueued("supplies", 51);
            Mainline.Tick();
            AssertQueued("supplies", 51);

            StoreStation.Instance.dayCounter = 54;
            Mainline.Tick();
            var supplies = Start("supplies");
            int dismissalsBeforeSupplies = PlayerStore.Instance.Dismissals;
            Play(supplies.mainDialogue);
            Assert(ReferenceEquals(PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(), supplies) &&
                PlayerStore.Instance.Dismissals == dismissalsBeforeSupplies && !Mainline.Has("supplies") &&
                StoryDirector.Read(Mainline.Prefix + "supplies").CompletedDay < 0,
                "Finishing the purchase request must leave Quorra at the counter with the supply visit still unfinished.");
            Assert(supplies.clientIntent == StoreClient.ClientIntent.BUY && supplies.useClientBudget && supplies.GetBudget() == Mainline.Catalog.SupplyBudget,
                "The supply visit becomes a native buyer with an enforced configurable budget.");
            Mainline.Tick();
            Assert(!PlayerStore.Instance.storeClientManager.clientStack.Any(client => client.identifier == Mainline.Prefix + "supplies"),
                "The active trading visit cannot be queued again while Quorra waits for goods.");
            PlayerStore.Instance.DismissCurrentClient(false);
            Assert(Mainline.Has("supplies") && StoryDirector.Read(Mainline.Prefix + "supplies").CompletedDay == 54,
                "Dismissing without a single sale still completes the supply request.");
            StoreStation.Instance.dayCounter = 60;
            PlayerStore.Instance.UnlockedServices.Add(NightShiftClient.UpgradeId);
            ModHook.RaiseUpgradeUnlocked(NightShiftClient.UpgradeId);
            Assert(Mainline.Read().Days["guide_eligible"] == 60, "The guide timer starts when both prerequisites first hold.");
            AssertQueued("guide_visit", 60);
            StoreStation.Instance.dayCounter = 62;
            Mainline.Tick();
            var guide = Start("guide_visit");
            EmporiumEntry.Instance.frontInvinvElement.overrideLockInsert = true;
            Play(guide.mainDialogue);
            Assert(!Mainline.Has("guide") && Mainline.Read().PendingItems.ContainsKey("guide"), "A blocked delivery does not begin the obtained-item timer.");
            EmporiumEntry.Instance.frontInvinvElement.overrideLockInsert = false;
            MainlineDelivery.Retry();
            Assert(Mainline.Read().Days["guide"] == 62 && Mainline.Read().Delivered.Contains("guide"), "A successful retry commits the gift and its acquisition day together.");
            Assert(MainlinePhone.CallKey(false) == "identity_second" && !Mainline.Has("poison_news"),
                "Receiving the guide immediately opens the second identity call independently of the poison news deadline.");
            FinishCall(false);
            MainlineDelivery.Retry();
            Assert(PlayerStore.Instance.FindAllItem().Count(item => item.identifier == "age_of_agi.ai_research_guide") == 1, "Gift retries cannot duplicate the guide.");

            // Purchase date 37 means the story-day-20 floor was day 57. A late guide waits until T + 2.
            StoreStation.Instance.dayCounter = 63; Mainline.Tick();
            Assert(!Mainline.Has("poison_news") && Mainline.Read().Delivered.Contains("formal_card"),
                "The identity card arrives the next day while late poison news still waits for guide plus two.");
            StoreStation.Instance.dayCounter = 64; Mainline.Tick();
            Assert(Mainline.Has("poison_news"), "The poison report retains its explicit guide-plus-two exception.");
            AssertQueued("investigation", 64);

            var net = DirectoryMaster.Item(NetworkSwitchUpgrades.SwitchId);
            GeneralHelper.SetItemOwned(net);
            net.ModifyTag(NetworkSwitchUpgrades.UpgradesTag, tag => tag.Enable().SetInt(12));
            GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, net);
            Assert(MainlineDelivery.MissingEquipment().Length == 0, "Owned switches with installed access/disguise count as owned equipment.");
            StoreStation.Instance.dayCounter = 66; Mainline.Tick();
            var investigation = Start("investigation"); Play(investigation.mainDialogue);
            Assert(Mainline.Has("investigation_started") && !MainlineDelivery.MissingEquipment().Any(), "Investigation delivers its log and respects already-installed upgrades.");
            Mainline.Obtained(new[] { new GameItem { Id = "age_of_agi.doctor_transfer_cancelled" } });
            StoreStation.Instance.dayCounter = 67;
            Mainline.Obtained(new[] { new GameItem { Id = "age_of_agi.doctor_reappointed" } });
            Assert(Mainline.Read().Days["evidence_complete"] == 67 && MainlinePhone.CallKey(false) == "quorra_report" &&
                PlayerStore.Instance.PhoneClientDict[MainlinePhone.QuorraNumber].phoneState == StorePhoneClient.PhoneState.Regular,
                "The last evidence immediately opens Quorra's settlement and refreshes native phone readiness.");
            FinishCall(false);
            Assert(Mainline.Read().Days["mentor_due"] == 68, "Same-day settlement schedules the following actual day.");
            Assert(!PlayerStore.Instance.storeClientManager.clientStack.Any(client => client.identifier == Mainline.Prefix + "mentor"),
                "A next-day appointment cannot arrive on the call day.");
            StoreStation.Instance.dayCounter = 68; Mainline.Tick();
            AssertQueued("mentor", 68);
            StoreStation.Instance.dayCounter = 71; Mainline.Tick(); CheckEvidencePresentation();
            Assert(Mainline.Has("investigation_complete"), "The mentor visit completes the investigation.");
            Mainline.Tick();
            Assert(StoryDirector.Read(Mainline.Prefix + "y_first").TriggerDay < 0 &&
                !PlayerStore.Instance.storeClientManager.clientStack.Any(client => client.identifier == Mainline.Prefix + "y_first"),
                "Y cannot follow Quorra on the day the doctor's disappearance is revealed.");
            StoreStation.Instance.dayCounter = 72; Mainline.Tick();
            AssertQueued("y_first", 72);

            var y = Start("y_first");
            int before = PlayerStore.Instance.StoryCash;
            EmporiumEntry.Instance.frontInvinvElement.overrideLockInsert = true;
            Play(y.mainDialogue);
            Assert(!PlayerStore.Instance.FindAllItem(false).Any(item => item.identifier == "age_of_agi.mysterious_encrypted_data0") &&
                !Mainline.Has("y_accepted0") && PlayerStore.Instance.StoryCash == before,
                "Blocked offer placement leaves acceptance and the deposit pending.");
            EmporiumEntry.Instance.frontInvinvElement.overrideLockInsert = false;
            MainlineStories.RetryOffer();
            var offer = EmporiumEntry.Instance.frontInvinvElement.childItems.Single(item => item.identifier == "age_of_agi.mysterious_encrypted_data0");
            Assert(offer.GetBaseValue() == 0 && !offer.Owned, "Y's commission uses a native zero-price purchase.");
            CheckYOfferMovement(offer);
            MainlineStories.ClearOffer();
            y = Start("y_first"); Play(y.mainDialogue);
            Assert(PlayerStore.Instance.FindAllItem(false).Count(item => item.identifier == offer.identifier) == 1 &&
                ReferenceEquals(offer.parentInventory, EmporiumEntry.Instance.backInvinvElement) && PlayerStore.Instance.StoryCash == before,
                "Rebuilding the unfinished visit reuses its unpurchased offer on the player's counter without duplicating or accepting it.");
            y.onItemSold(offer, 0); GeneralHelper.SetItemOwned(offer); y.onItemSold(offer, 0);
            Assert(PlayerStore.Instance.StoryCash == before + Mainline.Catalog.YDeposit, "Acceptance pays the deposit once even with repeated callbacks.");
            Play(y.acceptDealDialogue);
            Assert(Mainline.Has("y_first") && Mainline.Read().Delivered.Contains("y_card"), "Post-purchase dialogue delivers the contact card and opens Y's phone.");
            Assert(!ShownContact(MainlinePhone.YNumber), "Receiving Y's card cannot mark the contact as already dialed.");
            StoreStation.Instance.dayCounter = 75;
            Mainline.Obtained(new[] { new GameItem { Id = "age_of_agi.mysterious_data0" } });
            Assert(MainlinePhone.CallKey(true) == "y_report", "Y's settlement opens on the day its output is obtained.");
            PlayerStore.Instance.PhoneClientDict[MainlinePhone.YNumber].phoneState = StorePhoneClient.PhoneState.NotResponding;
            MainlineQuickCallPatch.Prefix(MainlinePhone.YNumber);
            Assert(ShownContact(MainlinePhone.YNumber) && PlayerStore.Instance.PhoneClientDict[MainlinePhone.YNumber].phoneState == StorePhoneClient.PhoneState.Regular,
                "Quick dial refreshes a stale unavailable contact before the native answer check.");
            var output = DirectoryMaster.Item("age_of_agi.mysterious_data0"); GeneralHelper.SetItemOwned(output);
            GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, output);
            StoreStation.Instance.dayCounter = 76; Mainline.Tick();
            Assert(MainlinePhone.CallKey(true) == "y_report", "An unreported settlement stays available on later days.");
            StoreStation.Instance.dayCounter = 78; Mainline.Tick(); FinishCall(true);
            Assert(Mainline.Read().Days["y_pickup_due"] == 79, "A delayed report schedules pickup from the actual call day, not the acquisition day.");
            Assert(!PlayerStore.Instance.storeClientManager.clientStack.Any(client => client.identifier == Mainline.Prefix + "y_pickup"),
                "Y's pickup remains a next-day appointment.");
            StoreStation.Instance.dayCounter = 79; Mainline.Tick();
            var pickup = Start("y_pickup");
            Dialogue choice = Play(pickup.mainDialogue);
            choice.choices[0].Item3(); Play(choice.choices[0].Item2.nextDialogue);
            Assert(output.Destroyed && Mainline.Has("y_complete") && PlayerStore.Instance.StoryCash == before + Mainline.Catalog.YDeposit + Mainline.Catalog.YPayment,
                "Y pickup removes the delivered item and pays the balance exactly once.");
            AssertQueued("y_second", 79);
            Play(Start("y_second").mainDialogue);
            var second = EmporiumEntry.Instance.frontInvinvElement.childItems.Single(item => item.identifier == "age_of_agi.mysterious_encrypted_data1");
            CheckYOfferMovement(second);
            var secondClient = PlayerStore.Instance.currentClientInstance.GetClientBlueprint();
            secondClient.onItemSold(second, 0); GeneralHelper.SetItemOwned(second); Play(secondClient.acceptDealDialogue);
            Assert(Mainline.Has("y_second") && MainlinePhone.CallKey(true) == "y_progress", "The generic progress query also covers the second accepted commission.");
            Mainline.Obtained(new[] { new GameItem { Id = "age_of_agi.mysterious_data1" } });
            Assert(MainlinePhone.CallKey(true) == null, "The second commission has no further settlement or asset-purchase scene.");
            var saved = Mainline.Read(); Mainline.Save(saved);
            var contacts = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<long, StorePhoneClient>>(
                Newtonsoft.Json.JsonConvert.SerializeObject(PlayerStore.Instance.PhoneClientDict));
            PlayerStore.Instance.PhoneClientDict.Clear();
            foreach (var contact in contacts) PlayerStore.Instance.PhoneClientDict.Add(contact.Key, contact.Value);
            ModHook.RaiseLoaded();
            Assert(ShownContact(MainlinePhone.QuorraNumber) && ShownContact(MainlinePhone.YNumber) &&
                MainlinePhone.CallKey(false) == null && MainlinePhone.CallKey(true) == null,
                "Contact state roundtrips and reload refreshes retain both discovered entries when neither can answer.");
            bool nativeVisibility = false;
            Assert(MainlineContactVisibilityPatch.Prefix(new StorePhoneClient { dialogFuncId = "fixture_native_contact", dialedBefore = true }, ref nativeVisibility),
                "Native contacts retain their original phone-book rules.");
            Assert(Mainline.Read().UnlockDay == 37 && Mainline.Read().Days["y_complete"] == 79 &&
                PlayerStore.Instance.StoryCash == before + Mainline.Catalog.YDeposit + Mainline.Catalog.YPayment,
                "Current-format reload preserves the epoch, completion dates and single-payment ledger.");
        }
        finally { lifecycle.OnDisable(); PlayerStore.Instance = null; }
        Console.WriteLine("PASS: owned Astar failure event and blackout lifetime without chained native events, separate calendar shorthand and article body, relative story calendar, calls, deliveries, single payments and second order.");
    }

    private static void CheckAstarFailureEvent(MainlineNews spec)
    {
        var manager = StoreStation.Instance.storeEventManager;
        manager.Activated.Clear();
        Mainline.Tick();
        var failure = manager.Activated.Single();
        Assert(failure.identifier == Mainline.AstarFailureEventId && failure.eventType == StoreEvent.EventType.THREAT &&
            failure.duration == spec.Duration && failure.negociationDatas.Sum(modifier => modifier.value) > 0,
            "The Astar failure itself is the red threat/price event for its configured duration.");
        Assert(failure.displayName == Mainline.Text(spec.ShortNameKey) && failure.newsName == Mainline.Text(spec.TitleKey) &&
            failure.newsDescription == Mainline.Text(spec.BodyKey),
            "Calendar shorthand and article title remain separate; the article displays its body directly.");
        Assert(manager.BlackoutActiveOnCheck && manager.BlackoutChecks > 0 && manager.IsBlackoutEventActive(),
            "Native power checks recognize the active Astar event directly.");
        Mainline.Tick();
        Assert(manager.Activated.Count == 1 && !manager.IsEventActive("stationWideBlackout") && !manager.IsEventActive("powerShortage"),
            "Publishing and retries never activate an additional native blackout event.");
        manager.Activated.Remove(failure);
        Assert(!manager.IsBlackoutEventActive(), "Native expiry/removal of the Astar event also ends its blackout.");
        var nativeBlackout = new StoreEvent { identifier = "powerShortage" };
        manager.Activated.Add(nativeBlackout);
        Assert(manager.IsBlackoutEventActive(), "Independent native blackouts still retain their original effect.");
        manager.Activated.Clear();
        var store = PlayerStore.Instance;
        PlayerStore.Instance = null;
        PlayerStore.ForbidLazyCreation = true;
        int reads = PlayerStore.InstanceReads;
        try
        {
            bool result = false;
            MainlineBlackoutPatch.Postfix(manager, ref result);
            Assert(!result && PlayerStore.InstanceReads == reads, "The owned-event query cannot lazily construct a player store.");
        }
        finally { PlayerStore.ForbidLazyCreation = false; PlayerStore.Instance = store; }
    }

    private static void CheckNewsOnlyReportsAndAftermath()
    {
        var manager = StoreStation.Instance.storeEventManager;
        var restored = new MainlineNews { Id = "fixture_restored", Day = 2, Duration = 1,
            TitleKey = "fixture_restoration", BodyKey = "fixture_body" };
        var aftermath = new MainlineNews { Id = "fixture_aftermath", Day = 2, Duration = 2,
            TitleKey = "fixture_farm_story", ShortNameKey = "fixture_aftermath_short", BodyKey = "fixture_body" };
        aftermath.Modifiers.Add("FOOD", 19);
        aftermath.Modifiers.Add("WEAPON", 23);
        var attack = new MainlineNews { Id = "fixture_attack", Day = 2, Duration = 1,
            TitleKey = "fixture_attack_report", BodyKey = "fixture_body" };
        attack.Modifiers.Add("electronics", 0);
        Mainline.Catalog.News.AddRange(new[] { restored, aftermath, attack });
        StoreStation.Instance.dayCounter = Mainline.Read().UnlockDay + 2;
        Mainline.Tick();
        var articles = manager.GetActiveEvents();
        Assert(articles.Count == 3 && articles.Count(article => article.eventType == StoreEvent.EventType.COSMETIC) == 2,
            "Each independent article remains available to the newspaper; reports without effective modifiers use native cosmetic presentation without expiry stamps.");
        var calendar = manager.GetActiveEventOnDay(Mainline.Day);
        Assert(calendar.Count == 1 && calendar[0].displayName == Mainline.Text(aftermath.ShortNameKey) &&
            calendar[0].eventType == StoreEvent.EventType.NORMALE && calendar[0].negociationDatas.Count == 2,
            "Day-two reports produce a single named aftermath entry carrying the food and weapon effects.");
        Assert(manager.GetActiveEventOnDay(Mainline.Day + 1).Single() == calendar[0] &&
            manager.GetActiveEventOnDay(Mainline.Day + 2).Count == 0,
            "The aftermath spans exactly its two configured days, with cosmetic reports excluded from the calendar.");
        Mainline.Tick();
        Assert(manager.GetActiveEvents().Count == 3 && manager.GetActiveEventOnDay(Mainline.Day).Count == 1,
            "Repeated publication checks cannot duplicate articles or calendar entries.");
        manager.Activated.Clear();
    }

    private static void CheckNewsTopicBuyers()
    {
        foreach (var pair in new[] { (Template: "water", Type: "WATER"), (Template: "food", Type: "FOOD"), (Template: "medical", Type: "MEDICAL") })
        {
            var client = MainlineStories.WorldVisitor(new MainlineVisitor { Id = "fixture_" + pair.Template, Template = pair.Template });
            PlayerStore.Instance.currentClientInstance = new StoreClientInstance { Client = client };
            int dismissals = PlayerStore.Instance.Dismissals;
            Play(client.mainDialogue);
            Assert(client.NativeTemplate == "fixture_event_" + pair.Type && client.useClientBudget && client.GetBudget() > 0 &&
                client.clientBuyingTagList.Contains(pair.Type) && client.dismissable,
                "News-topic visitors retain the selected native buyer's budget, purchase category and ordinary dismissal.");
            Assert(PlayerStore.Instance.currentClientInstance?.GetClientBlueprint() == client && PlayerStore.Instance.Dismissals == dismissals &&
                client.Introductions == 1,
                "Finishing the news greeting preserves the native greeting-tail callback and leaves the visitor available for trading.");
            if (pair.Template == "water")
            {
                var water = new GameItem { Id = "fixture_water" };
                water.EnableTag("WATER");
                Assert(client.willAcceptItem != null && client.willAcceptItem(water), "The native water acceptance predicate survives the topic replacement.");
            }
            Play(client.acceptDealDialogue);
            Assert(client.DealAcceptedCalls == 1, "Native accepted-deal callbacks remain attached to the original completion dialogue.");
            PlayerStore.Instance.DismissCurrentClient(false);
        }
        bool rejected = false;
        try { MainlineStories.WorldVisitor(new MainlineVisitor { Id = "fixture_invalid", Template = "talk" }); }
        catch (InvalidOperationException) { rejected = true; }
        Assert(rejected, "World-news visitor factories must not silently create a dialogue-only visitor.");
    }

    private static void CheckStaggeredNewsVisitors()
    {
        var first = new MainlineVisitor { Id = "fixture_water", FromDay = 2, ThroughDay = 2, Template = "water" };
        var second = new MainlineVisitor { Id = "fixture_food", FromDay = 3, ThroughDay = 3, Template = "food" };
        var third = new MainlineVisitor { Id = "fixture_medical", FromDay = 3, ThroughDay = 3, Template = "medical" };
        var manager = PlayerStore.Instance.storeClientManager;
        Mainline.Catalog.Visitors.AddRange(new[] { first, second, third });
        int epoch = Mainline.Read().UnlockDay;
        try
        {
            manager.clientStack.Clear();
            StoreStation.Instance.dayCounter = epoch + 2;
            ModHook.RaiseStoryGenerate(manager);
            ModHook.RaiseStoryGenerate(manager);
            Assert(manager.clientStack.Count == 1 && manager.clientStack[0].identifier == Mainline.Prefix + "fixture_water_" + Mainline.Day,
                "The first event day queues only its assigned topic, without duplicates on repeated generation.");
            var firstVisit = manager.clientStack[0];
            manager.clientStack.Clear();
            PlayerStore.Instance.currentClientInstance = new StoreClientInstance { Client = firstVisit };
            Play(firstVisit.mainDialogue);
            PlayerStore.Instance.DismissCurrentClient(false);
            ModHook.RaiseStoryGenerate(manager);
            Assert(manager.clientStack.Count == 0, "An already handled topic does not return during the same day.");

            StoreStation.Instance.dayCounter = epoch + 3;
            ModHook.RaiseStoryGenerate(manager);
            string[] expected = new[] { Mainline.Prefix + "fixture_food_" + Mainline.Day, Mainline.Prefix + "fixture_medical_" + Mainline.Day };
            Assert(manager.clientStack.Select(client => client.identifier).OrderBy(id => id).SequenceEqual(expected.OrderBy(id => id)),
                "The second event day queues its different topics instead of replaying the first day's dialogue.");
            manager.clientStack.Clear();
            ModHook.RaiseStoryGenerate(manager);
            ModHook.RaiseStoryGenerate(manager);
            Assert(manager.clientStack.Count == 2, "Runtime queue reconstruction restores only that day's pending topics, once each.");
            manager.clientStack.Clear();
            StoreStation.Instance.dayCounter = epoch + 4;
            ModHook.RaiseStoryGenerate(manager);
            Assert(manager.clientStack.Count == 0, "Expired daily assignments cannot spill into the following day.");
        }
        finally
        {
            Mainline.Catalog.Visitors.Remove(first);
            Mainline.Catalog.Visitors.Remove(second);
            Mainline.Catalog.Visitors.Remove(third);
            manager.clientStack.Clear();
        }
    }

    private static void CheckYOfferMovement(GameItem offer)
    {
        int placements = PlayerStore.Instance.StolenRequests.Count;
        offer.parentInventory.Remove(offer);
        MainlineStories.RetryOffer();
        MainlineStories.RetryOffer();
        Assert(PlayerStore.Instance.StolenRequests.Count == placements &&
            !EmporiumEntry.Instance.frontInvinvElement.childItems.Any(item => item.identifier == offer.identifier),
            "Holding Y's already-placed offer in a drag cannot trigger a replacement.");
        Assert(GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, offer) == 0, "The offer fits the player's counter.");
        MainlineStories.RetryOffer();
        Assert(!offer.Owned && PlayerStore.Instance.FindAllItem(false).Count(item => item.identifier == offer.identifier) == 1 &&
            PlayerStore.Instance.StolenRequests.Count == placements,
            "Moving an unpurchased offer to the player's counter cannot generate another container.");
    }

    private static void AssertQueued(string id, int day)
    {
        string identifier = Mainline.Prefix + id;
        Assert(Mainline.Day == day && StoryDirector.Read(identifier).TriggerDay == day &&
            PlayerStore.Instance.storeClientManager.clientStack.Count(client => client.identifier == identifier) == 1,
            "A zero-delay visit must be armed and queued exactly once on its prerequisite day: " + id);
    }

    private static StoreClient Start(string id)
    {
        var story = MainlineStories.Definitions().Single(value => value.Id == Mainline.Prefix + id);
        var client = StoryDirector.Create(story);
        PlayerStore.Instance.storeClientManager.clientStack.RemoveAll(value => value.identifier == client.identifier);
        PlayerStore.Instance.currentClientInstance = new StoreClientInstance { Client = client };
        return client;
    }

    private static Dialogue Play(Dialogue head)
    {
        Dialogue tail = head;
        for (var line = head; line != null; line = line.nextDialogue)
        {
            tail = line; line.startAction?.Invoke(); line.ExecuteEndAction();
            if (line.choices.Count > 0) return line;
        }
        return tail;
    }

    private static void FinishCall(bool y)
    {
        long number = y ? MainlinePhone.YNumber : MainlinePhone.QuorraNumber;
        MainlineCallPatch.Prefix(number);
        var caller = PlayerStore.Instance.PhoneClientDict[number];
        PhoneUIManager.Instance.currentPhoneClient = caller;
        var tail = Play(PhoneClientList.DialogFuncs[caller.dialogFuncId](caller));
        if (tail.choices.Count > 0)
        {
            tail.choices[0].Item3?.Invoke();
            Play(tail.choices[0].Item2.nextDialogue);
        }
    }

    private static bool ShownContact(long number)
    {
        StorePhoneClient contact = PlayerStore.Instance.PhoneClientDict[number];
        bool shown = false;
        return MainlineContactVisibilityPatch.Prefix(contact, ref shown) ? contact.ShownInPhoneBook() : shown;
    }

    private static void CheckEvidencePresentation()
    {
        var warehouse = EmporiumEntry.Instance.invElement;
        var front = EmporiumEntry.Instance.frontInvinvElement;
        var first = new GameItem { Id = "age_of_agi.doctor_transfer_cancelled" }
            .SetShape(new GridShapeBuilder().SetData(new byte[] { 1, 1 }, 2));
        var second = new GameItem { Id = "age_of_agi.doctor_reappointed" }
            .SetShape(new GridShapeBuilder().SetData(new byte[] { 1, 1 }, 1));
        GraphUtils.TryAcceptAll(warehouse, first);
        GraphUtils.TryAcceptAll(warehouse, second);
        var choice = Play(Start("mentor").mainDialogue);
        Assert(choice.choices.Count == 1 && first.parentInventory == warehouse && second.parentInventory == warehouse &&
            !Mainline.Has("investigation_complete"), "The delivery visit waits for an explicit player choice before moving the existing documents.");

        front.overrideLockInsert = true;
        choice.choices[0].Item3();
        choice = Play(choice.choices[0].Item2.nextDialogue);
        Assert(choice.choices.Count == 1 && first.parentInventory == warehouse && second.parentInventory == warehouse,
            "A locked counter retains both originals and returns to the handover choice.");
        front.overrideLockInsert = false;
        warehouse.overrideLockRemove = true;
        Assert(!QuorraEvidencePresentation.TryPresent(), "A locked source inventory cannot be used for presentation.");
        warehouse.overrideLockRemove = false;
        warehouse.Expel(second);
        Assert(!QuorraEvidencePresentation.TryPresent() && first.parentInventory == warehouse,
            "A missing document cannot move the other document or create a substitute.");
        warehouse.UncheckedAccept(second);

        GridShape firstShape = first.modifiedShape.Clone(), secondShape = second.modifiedShape.Clone();
        front.AfterAccept = _ => front.RejectTransfer = true;
        Assert(!QuorraEvidencePresentation.TryPresent() && first.parentInventory == warehouse && second.parentInventory == warehouse &&
            first.modifiedShape.minX == firstShape.minX && first.modifiedShape.minY == firstShape.minY &&
            second.modifiedShape.minX == secondShape.minX && second.modifiedShape.minY == secondShape.minY,
            "A rejected second transfer rolls the first original back to its source position.");
        front.AfterAccept = null;
        front.RejectTransfer = false;

        choice.choices[0].Item3();
        var handover = choice.choices[0].Item2.nextDialogue;
        handover.startAction();
        Assert(first.parentInventory == front && second.parentInventory == front && first.Owned && second.Owned &&
            !first.Destroyed && !second.Destroyed && handover.nextDialogue != null &&
            StoryDirector.Read(Mainline.Prefix + "mentor").Has(QuorraEvidencePresentation.PresentedFlag),
            "Choosing handover presents both owned originals before linking the reading pause and mentor dialogue.");
        int movesAfterSave = 0;
        front.AfterAccept = _ => movesAfterSave++;
        Play(Start("mentor").mainDialogue);
        front.AfterAccept = null;
        Assert(movesAfterSave == 0 && Mainline.Has("investigation_complete"),
            "Resuming the saved handover does not move or duplicate the documents and completes the existing story.");
    }

    private static void CheckPhoneSpeed()
    {
        var ui = DialoguePhoneUIManager.Instance;
        var store = StoreUIManager.Instance;
        ui.clientBubble.typewriter.Speed = 0.9f;
        ui.playerBubble.typewriter.Speed = 1.1f;
        PhoneUIManager.Instance.currentPhoneClient = PlayerStore.Instance.PhoneClientDict[MainlinePhone.QuorraNumber];
        MainlinePhoneTextSpeedPatch.Prefix();
        Assert(ui.clientBubble.typewriter.Speed == 0.42f && ui.playerBubble.typewriter.Speed == 0.42f,
            "Both story phone speakers use the native store's already locale-adjusted speed.");
        store.FixtureTypingSpeed = 0.21f;
        store.SetTypewriterSpeed();
        Assert(ui.clientBubble.typewriter.Speed == 0.21f && ui.playerBubble.typewriter.Speed == 0.21f,
            "Applying a new store setting updates an ongoing story call without multiplying the locale coefficient again.");
        MainlinePhonePlayerTextSpeedPatch.Prefix();
        MainlinePhoneSpeedStopPatch.Postfix();
        Assert(ui.clientBubble.typewriter.Speed == 0.9f && ui.playerBubble.typewriter.Speed == 1.1f,
            "Interrupting restores each phone bubble's original speed after repeated updates.");
        PhoneUIManager.Instance.currentPhoneClient = new StorePhoneClient { dialogFuncId = "fixture_native_contact" };
        MainlinePhoneTextSpeedPatch.Prefix();
        Assert(ui.clientBubble.typewriter.Speed == 0.9f && ui.playerBubble.typewriter.Speed == 1.1f,
            "Ordinary native phone contacts retain their original typing speeds.");
        PhoneUIManager.Instance.currentPhoneClient = null;
        store.FixtureTypingSpeed = 0.42f;
    }

    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
}
