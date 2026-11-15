using AgeOfAgi;
using AgeOfAgi.Items;
using AgeOfAgi.Items.Logic.DataContent;
using AgeOfAgi.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

internal static class ElectronicsEventChecks
{
    private static readonly string[] informationEventIds =
    {
        ElectronicsEvents.CryptoBoomId, ElectronicsEvents.AstarBreakthroughId, ElectronicsEvents.ElectronicsSurgeId,
        ElectronicsEvents.CryptoCrashId, ElectronicsEvents.AiFearId
    };

    internal static void Run(IReadOnlyList<ItemDefinition> items)
    {
        CheckStockValidation(items);
        var loaded = Program.PrepareLoadedMod(items);
        foreach (string locale in new[] { "zh", "en" }) ModHelper.Translations[locale] = Program.ReadLocale(locale);
        AddSyntheticTranslations();
        var mod = new AgeOfAgiMod();
        mod.Init(loaded.Manifest);
        mod.OnEnable();
        PlayerStore.Instance = new PlayerStore { Attractiveness = 400 };
        EmporiumEntry.Instance = new EmporiumEntry();
        StoreStation.Instance.dayCounter = 20;
        Action<StoreClient> otherInformation = client => { };
        StoreClientListInformation.informationList.Add(otherInformation);
        StoreClientListInformation.informationListProba.Add(37);
        StoreClientListInformation.informationEventIds.Add("fixture.other_information");
        Dialogue disabledInformationTail = null;
        try
        {
            ModHook.RaiseItemDirectoryInit(new ModItemDirectory());
            Assert(StoreEventManager.normalEventBlueprints.Any(blueprint => blueprint.identifier == ElectronicsEvents.CryptoBoomId) &&
                StoreEventActionDict.actions.ContainsKey(ElectronicsEvents.CryptoBoomId + "addClientAction"),
                "Market events register their weighted blueprints and daily client actions.");
            ModHook.RaiseItemDirectoryInit(new ModItemDirectory());
            Assert(StoreEventManager.normalEventBlueprints.Count(blueprint => blueprint.identifier == ElectronicsEvents.CryptoBoomId) == 1,
                "Repeated scene registration cannot duplicate an event blueprint.");
            CheckInformationRegistration(otherInformation);
            CheckInformationSelection();
            disabledInformationTail = CheckInformationDelivery();

            string debugEventName = "Spawn " + ElectronicsEvents.CryptoBoomId.Substring(ModConstants.ModId.Length + 1);
            ModHelper.DebugActions[AgeOfAgi.Debugging.ModDebugMenu.Events.Title]();
            CustomUIWindow.Last.Get(debugEventName).Click();
            Assert(StoreStation.Instance.storeEventManager.Activated.Last().identifier == ElectronicsEvents.CryptoBoomId &&
                PlayerStore.Instance.storeClientManager.clientStack.Count == 0,
                "The event group dispatches to native event activation rather than spawning a visitor directly.");

            PlayerStore.Instance = null;
            int activatedCount = StoreStation.Instance.storeEventManager.Activated.Count;
            CustomUIWindow.Last.Get(debugEventName).Click();
            Assert(!PlayerStore.HasInstance && StoreStation.Instance.storeEventManager.Activated.Count == activatedCount,
                "Debug actions before scene setup must not construct PlayerStore or activate events.");
            PlayerStore.Instance = new PlayerStore { Attractiveness = 400 };

            var spec = new ElectronicsEvents.EventSpec("age_of_agi.fixture_market_event", "fixture_market_event",
                new[] { ElectronicsEventClients.CryptoFanId, ElectronicsEventClients.CryptoSecondhandId },
                new ElectronicsEvents.Modifier("fixture_market_type", 17));
            StoreEvent storeEvent = ElectronicsEvents.CreateEvent(spec);
            Assert(storeEvent.identifier == spec.Id && storeEvent.addClientFromEventActionId == spec.ActionId &&
                storeEvent.negociationDatas.Single().itemType == "fixture_market_type" &&
                storeEvent.negociationDatas.Single().value == 17 && storeEvent.duration > 0,
                "Event construction maps an independent type modifier and daily action without depending on balance tables.");
            spec.QueueClient();
            StoreClient queued = PlayerStore.Instance.storeClientManager.clientStack.Single();
            Assert(queued.eventSourceId == spec.Id && spec.ClientIds.Contains(queued.identifier),
                "A daily event action queues one configured visitor and preserves its source event.");
            PlayerStore.Instance.storeClientManager.clientStack.Clear();

            CheckPredicates();
            CheckConditionalSeller();
            CheckStockDelivery();

            StoreEventActionDict.actions[ElectronicsEvents.CryptoBoomId + "addClientAction"]();
            Assert(PlayerStore.Instance.storeClientManager.clientStack.Single().eventSourceId == ElectronicsEvents.CryptoBoomId,
                "The registered native action queues a visitor belonging to its event.");
        }
        finally
        {
            mod.OnDisable();
            int queuedCount = StoreStation.Instance.storeEventManager.Queued.Count;
            disabledInformationTail?.ExecuteEndAction();
            Assert(StoreStation.Instance.storeEventManager.Queued.Count == queuedCount,
                "A retained information dialogue cannot deliver or queue an event after disable.");
            Assert(!StoreClientListInformation.informationEventIds.Contains(ElectronicsEvents.CryptoBoomId) &&
                StoreClientListInformation.informationList.Single() == otherInformation &&
                StoreClientListInformation.informationListProba.Single() == 37 &&
                StoreClientListInformation.informationEventIds.Single() == "fixture.other_information",
                "Information routing never changes the other native information entries or weights.");
            bool availableAfterDisable = false;
            ElectronicsInformationAvailabilityPatch.Postfix(ref availableAfterDisable);
            Assert(!availableAfterDisable && ElectronicsInformationSelectionPatch.Prefix(new StoreClient()),
                "Disable restores native selection and availability even when patches are still installed.");
            StoreClientListInformation.informationList.Clear();
            StoreClientListInformation.informationListProba.Clear();
            StoreClientListInformation.informationEventIds.Clear();
            StoreStation.Instance.storeEventManager.Queued.Clear();
            StoreStation.Instance.storeEventManager.eventTracker.Clear();
            RNG.IntResults.Clear();
            RNG.RollSamples.Clear();
            Assert(!StoreEventManager.normalEventBlueprints.Any(blueprint => blueprint.identifier == ElectronicsEvents.CryptoBoomId) &&
                !StoreEventActionDict.actions.ContainsKey(ElectronicsEvents.CryptoBoomId + "addClientAction") &&
                PlayerStore.Instance.storeClientManager.clientStack.All(client => client.eventSourceId != ElectronicsEvents.CryptoBoomId),
                "Disable removes owned blueprints, actions and queued event visitors.");
            PlayerStore.Instance.currentClientInstance = null;
            PlayerStore.Instance = null;
            ModHelper.Translations.Clear();
            ModHelper.Locale = "en";
        }
        Console.WriteLine("PASS: electronics events, 20% paid information routing, uniform eligible event selection, cooldowns, delivery, isolated price modifiers, purchase rules, conditional food trading, frozen stock and owned cleanup.");
    }

    private static void CheckInformationRegistration(Action<StoreClient> otherInformation)
    {
        Assert(StoreClientListInformation.informationList.Single() == otherInformation &&
            StoreClientListInformation.informationListProba.Single() == 37 &&
            StoreClientListInformation.informationEventIds.Single() == "fixture.other_information",
            "Repeated registration preserves native weights and does not add a second mod selection path.");
        Assert(ElectronicsEvents.GetAvailableInformation().Select(spec => spec.Id).OrderBy(id => id)
            .SequenceEqual(informationEventIds.OrderBy(id => id)), "All five electronics events offer paid information.");
    }

    private static void CheckInformationSelection()
    {
        var manager = StoreStation.Instance.storeEventManager;
        var selections = informationEventIds.ToDictionary(id => id, id => 0);
        int nativeSelections = 0;
        // Enumerate every native integer roll outcome; no probabilistic test tolerance.
        for (int sample = 0; sample < 100; sample++)
        {
            var client = new StoreClient { acceptDealDialogue = new Dialogue() };
            Dialogue originalHead = client.acceptDealDialogue;
            RNG.RollSamples.Enqueue(sample);
            if (sample < 20) RNG.IntResults.Enqueue(sample % informationEventIds.Length);
            if (ElectronicsInformationSelectionPatch.Prefix(client))
            {
                nativeSelections++;
                Assert(client.acceptDealDialogue == originalHead && originalHead.plainText == null &&
                    client.acceptDealDialogueLastLine == null, "The native 80% branch keeps the native dialogue untouched.");
            }
            else
            {
                client.acceptDealDialogueLastLine.ExecuteEndAction();
                selections[manager.Queued.Last().Event.identifier]++;
            }
        }
        Assert(nativeSelections == 80 && selections.Values.All(count => count == 4),
            "Exactly 20 of 100 integer outcomes select mods, with all five uniform index outcomes reachable.");
        bool available = false;
        ElectronicsInformationAvailabilityPatch.Postfix(ref available);
        Assert(available, "Available mod information allows a visit when native information is exhausted.");

        foreach (string id in informationEventIds) manager.eventTracker[id] = 7;
        string remaining = informationEventIds.Last();
        manager.eventTracker.Remove(remaining);
        RNG.RollSamples.Enqueue(0);
        RNG.IntResults.Enqueue(0);
        var partial = new StoreClient { acceptDealDialogue = new Dialogue() };
        Assert(!ElectronicsInformationSelectionPatch.Prefix(partial), "A partially cooled mod pool remains eligible.");
        partial.acceptDealDialogueLastLine.ExecuteEndAction();
        Assert(manager.Queued.Last().Event.identifier == remaining, "Cooling events cannot enter the uniform mod draw.");

        manager.eventTracker[remaining] = 7;
        available = false;
        ElectronicsInformationAvailabilityPatch.Postfix(ref available);
        Assert(!available && ElectronicsInformationSelectionPatch.Prefix(new StoreClient()),
            "An empty mod pool leaves native availability and selection unchanged.");
        available = true;
        ElectronicsInformationAvailabilityPatch.Postfix(ref available);
        Assert(available, "Native information availability is preserved when the mod pool is exhausted.");
        manager.eventTracker.Clear();

        PlayerStore saved = PlayerStore.Instance;
        bool previousForbid = PlayerStore.ForbidLazyCreation;
        PlayerStore.Instance = null;
        PlayerStore.ForbidLazyCreation = true;
        try
        {
            int reads = PlayerStore.InstanceReads;
            available = false;
            ElectronicsInformationAvailabilityPatch.Postfix(ref available);
            Assert(!available && ElectronicsInformationSelectionPatch.Prefix(new StoreClient()) &&
                PlayerStore.InstanceReads == reads, "Information patches must not create PlayerStore before scene setup.");
        }
        finally
        {
            PlayerStore.Instance = saved;
            PlayerStore.ForbidLazyCreation = previousForbid;
        }
        Assert(RNG.RollSamples.Count == 0 && RNG.IntResults.Count == 0, "All scripted draw outcomes were consumed.");
        manager.Queued.Clear();
    }

    private static Dialogue CheckInformationDelivery()
    {
        var manager = StoreStation.Instance.storeEventManager;
        foreach (string locale in new[] { "zh", "en" })
        for (int index = 0; index < informationEventIds.Length; index++)
        {
            ModHelper.Locale = locale;
            var client = new StoreClient { displayName = "Fixture informant", acceptDealDialogue = new Dialogue(),
                acceptDealDialogueLastLine = new Dialogue() };
            Dialogue head = client.acceptDealDialogue;
            int before = manager.Queued.Count;
            RNG.RollSamples.Enqueue(0);
            RNG.IntResults.Enqueue(index);
            Assert(!ElectronicsInformationSelectionPatch.Prefix(client), "The selected mod information replaces native selection.");
            Assert(client.acceptDealDialogue == head && manager.Queued.Count == before,
                "Selecting information preserves the native dialogue head and does not queue an unpaid event.");
            Dialogue tail = head;
            while (tail.nextDialogue != null)
            {
                Assert(tail.endAction == null, "Information delivery must wait for the complete dialogue.");
                tail = tail.nextDialogue;
            }
            Assert(tail == client.acceptDealDialogueLastLine && tail.endAction != null &&
                head.plainText == (locale == "zh" ? "独立情报" : "Independent information"),
                "Localized information uses the final native completion host for its delivery callback.");
            tail.ExecuteEndAction();
            tail.ExecuteEndAction();
            Assert(manager.Queued.Count == before + 1, "Completion and dismissal cannot queue the same event twice.");
            var queued = manager.Queued.Last();
            Assert(queued.Event.identifier == informationEventIds[index] && queued.IsKnown && queued.DaysUntil > 0 &&
                queued.Event.SlipCount == 1 && queued.Event.SlipDaysUntil == queued.DaysUntil &&
                head.nextDialogue.plainText == queued.DaysUntil.ToString() &&
                tail.plainText == queued.Event.duration.ToString(),
                "The known future event, single native slip and information text share their frozen date and duration.");
        }
        ModHelper.Locale = "en";
        var retained = new StoreClient { acceptDealDialogue = new Dialogue() };
        RNG.RollSamples.Enqueue(0);
        Assert(!ElectronicsInformationSelectionPatch.Prefix(retained), "Prepare a deferred delivery for the disable check.");
        return retained.acceptDealDialogueLastLine;
    }

    private static void CheckPredicates()
    {
        GameItem unfinished = DirectoryMaster.Item("age_of_agi.btc_normal_unfinish");
        GameItem finished = DirectoryMaster.Item("age_of_agi.btc_normal");
        unfinished.SetGameItemType("crypto");
        finished.SetGameItemType("crypto");
        GameItem gpu = DirectoryMaster.Item("age_of_agi.gpu0");
        GameItem raw = DirectoryMaster.Item("age_of_agi.dc_common_data_disk");
        GameItem container = DirectoryMaster.Item("age_of_agi.data_container");
        GameItem part = DirectoryMaster.Item("age_of_agi.capacitors");
        GameItem model = DirectoryMaster.Item("age_of_agi.ai_trained");
        GameItem code = DirectoryMaster.Item("age_of_agi.part_enc_0");
        Assert(ElectronicsEventClients.AcceptsCrypto(unfinished) && ElectronicsEventClients.AcceptsCrypto(finished),
            "Crypto purchases treat finished and unfinished BTC equally.");
        Assert(ElectronicsEventClients.AcceptsCryptoAndGpu(gpu) && ElectronicsEventClients.AcceptsCryptoAndGpu(unfinished) &&
            !ElectronicsEventClients.AcceptsCryptoAndGpu(raw), "Crypto/GPU purchases reject unrelated electronics.");
        Assert(ElectronicsEventClients.AcceptsAstarGoods(raw) && ElectronicsEventClients.AcceptsAstarGoods(gpu) &&
            ElectronicsEventClients.AcceptsAstarGoods(container) && ElectronicsEventClients.AcceptsAstarGoods(unfinished) &&
            !ElectronicsEventClients.AcceptsAstarGoods(model) && !ElectronicsEventClients.AcceptsAstarGoods(code),
            "Astar buyers accept all affected electronics and containers while excluding unaffected models and code parts.");
        Assert(ElectronicsEventClients.AcceptsHardwareAndParts(gpu) && ElectronicsEventClients.AcceptsHardwareAndParts(part) &&
            !ElectronicsEventClients.AcceptsHardwareAndParts(raw) && !ElectronicsEventClients.AcceptsHardwareAndParts(container),
            "Repair purchases combine functional hardware and electronic parts only.");
        unfinished.EnableTag("NOT_FOR_RESALE");
        Assert(!ElectronicsEventClients.AcceptsCrypto(unfinished), "Native resale restrictions remain authoritative.");
        unfinished.DisableTag("NOT_FOR_RESALE");
    }

    private static void CheckConditionalSeller()
    {
        StoreClient client = ElectronicsEventClients.CreateClient(ElectronicsEventClients.CryptoDesperateSellerId);
        GameItem food = DirectoryMaster.Item("age_of_agi.btc_normal");
        food.SetGameItemType("FOOD");
        Assert(client.isOfferWholesale && client.clientIntent == StoreClient.ClientIntent.SELLNBUY &&
            !client.willAcceptItem(food), "The desperate investor offers wholesale BTC but cannot buy food before a real BTC sale.");
        client.onItemSold(DirectoryMaster.Item("age_of_agi.btc_normal_unfinish"), 1);
        Assert(client.willAcceptItem(food), "Buying at least one unfinished normal BTC unlocks food purchases for the current visit.");
        StoreClient nextVisit = ElectronicsEventClients.CreateClient(ElectronicsEventClients.CryptoDesperateSellerId);
        Assert(!nextVisit.willAcceptItem(food), "Food unlock state is not shared with a later visit.");
        foreach (string id in ElectronicsEventClients.SellerIds)
            Assert(ElectronicsEventClients.CreateClient(id).isOfferWholesale,
                "Every event seller supports the native whole-lot discount, including sellers who do not mention it.");
    }

    private static void CheckStockDelivery()
    {
        var inventory = EmporiumEntry.Instance.frontInvinvElement;
        inventory.childItems.ToList().ForEach(item => item.Destroy());
        StoreClient client = ElectronicsEventClients.CreateClient(ElectronicsEventClients.FearDataMerchantId);
        Dialogue delivery = client.mainDialogue;
        while (delivery.nextDialogue != null) delivery = delivery.nextDialogue;
        Assert(client != null && PlayerStore.Instance != null && delivery.endAction != null,
            "The event seller must bind stock delivery to the final dialogue line.");
        PlayerStore.Instance.currentClientInstance = new StoreClientInstance { Client = client };
        delivery.endAction();
        GameItem delivered = inventory.childItems.Single();
        int expected = (int)Math.Round(DataContentState.Capacity(delivered) * 0.25, MidpointRounding.AwayFromZero);
        Assert(DataContentState.Amount(delivered) == expected,
            "The independent seller fixture freezes the configured fraction of container data.");
        delivery.endAction();
        Assert(inventory.childItems.Count == 1, "Event seller dialogue cannot deliver the same stock twice.");
        inventory.childItems.ToList().ForEach(item => item.Destroy());
        PlayerStore.Instance.currentClientInstance = null;
    }

    private static void CheckStockValidation(IReadOnlyList<ItemDefinition> items)
    {
        const string header = "seller,item_id,count,data_fraction\n";
        string valid = header +
            "age_of_agi.crypto_crash_desperate,age_of_agi.btc_normal_unfinish,2,-1\n" +
            "age_of_agi.crypto_crash_angry_upper,age_of_agi.btc_rare_unfinish,1,-1\n" +
            "age_of_agi.ai_fear_angry_lower,age_of_agi.gpu0,1,-1\n" +
            "age_of_agi.ai_fear_data_merchant,age_of_agi.data_container,1,0.25\n" +
            "age_of_agi.ai_fear_astar_researcher,age_of_agi.hypo_data_container,1,0.75\n";
        var catalog = ElectronicsEventStockCatalog.Parse(items, valid, "fixture.csv");
        Assert(catalog.GetOffers(ElectronicsEventClients.CryptoDesperateSellerId).Count == 2 &&
            catalog.GetOffers(ElectronicsEventClients.FearDataMerchantId).Single().State == "fraction",
            "The stock parser expands explicit quantities and preserves independent data fractions.");
        ExpectInvalid(items, header + "other.seller,age_of_agi.gpu0,1,-1\n", "Unknown event seller");
        ExpectInvalid(items, header + "age_of_agi.crypto_crash_desperate,age_of_agi.gpu0,1,0.5\n", "Only data carriers");
        ExpectInvalid(items, header + "age_of_agi.crypto_crash_desperate,age_of_agi.gpu0,0,-1\n", "count must be positive");
    }

    private static void ExpectInvalid(IReadOnlyList<ItemDefinition> items, string csv, string message)
    {
        try
        {
            ElectronicsEventStockCatalog.Parse(items, csv, "invalid.csv");
            throw new Exception("Expected stock validation failure: " + message);
        }
        catch (Exception exception) when (exception.Message.Contains(message)) { }
    }

    private static void AddSyntheticTranslations()
    {
        string[] clientIds =
        {
            ElectronicsEventClients.CryptoFanId, ElectronicsEventClients.CryptoSecondhandId, ElectronicsEventClients.CryptoUpperId,
            ElectronicsEventClients.AstarFanId, ElectronicsEventClients.AstarInvestorId, ElectronicsEventClients.AstarDesperateId,
            ElectronicsEventClients.ElectronicsEnthusiastId, ElectronicsEventClients.ElectronicsRepairOwnerId,
            ElectronicsEventClients.ElectronicsHoarderId
        };
        clientIds = clientIds.Concat(ElectronicsEventClients.SellerIds).ToArray();
        foreach (string locale in new[] { "zh", "en" })
        {
            var entries = ModHelper.Translations[locale];
            foreach (string id in clientIds) entries[id + "_name"] = id;
            entries["fixture_market_event_news"] = "Fixture event";
            entries["fixture_market_event_display"] = "Fixture event";
            entries["fixture_market_event_desc"] = "Fixture event description";
            foreach (string id in informationEventIds)
            {
                string prefix = "event_" + id.Substring(ModConstants.ModId.Length + 1);
                entries[prefix + "_information"] = (locale == "zh" ? "独立情报" : "Independent information") + ";{0};{1}";
                entries[prefix + "_news"] = "Synthetic event news";
                entries[prefix + "_display"] = "Synthetic event name";
                entries[prefix + "_desc"] = "Synthetic market effects";
            }
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
