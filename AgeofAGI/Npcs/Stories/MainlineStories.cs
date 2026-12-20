using System;
using System.Collections.Generic;
using System.Linq;

namespace AgeOfAgi.Npcs.Stories
{
    internal static partial class MainlineStories
    {
        private static System.Action pendingOffer;
        private static StoreClient offerClient;

        internal static void RetryOffer()
        {
            if (PlayerStore.Instance.currentClientInstance?.GetClientBlueprint() == offerClient) pendingOffer?.Invoke();
        }

        internal static void ClearOffer() { pendingOffer = null; offerClient = null; }
        internal static IEnumerable<StoryDefinition> Definitions()
        {
            var intro = QuorraStory.CreateDefinition();
            intro.UpgradeId = null;
            yield return intro;
            // The request opens native trading; OnDismiss completes this visit.
            yield return Visit("supplies", "supplies", null);
            yield return Visit("guide_visit", "guide", "guide_visit");
            var investigation = Visit("investigation", "investigation_open", "investigation_started");
            investigation.Nodes.Clear();
            investigation.StartNode = "investigation_open_0";
            AddBlock(investigation, "investigation_open", null, null);
            investigation.Nodes["investigation_open_0"].UseClientGreeting = true;
            Last(investigation, "investigation_open").SelectNext = session => Mainline.Has("identity") ? "investigation_main_0" : "investigation_identity_0";
            investigation.Nodes["investigation_open_0"].Enter = session => Mainline.Mark("investigation_visit_started");
            AddBlock(investigation, "investigation_identity", "investigation_main_0", null);
            AddBlock(investigation, "investigation_main", null, null);
            Last(investigation, "investigation_main").SelectNext = session => MainlineDelivery.MissingEquipment().Length > 0 ? "investigation_equipment_0" : "investigation_end_0";
            AddBlock(investigation, "investigation_equipment", "investigation_end_0", null);
            AddBlock(investigation, "investigation_end", null, "investigation_started");
            yield return investigation;
            var mentor = Visit("mentor", "mentor_delivery", null);
            Last(mentor, "mentor_delivery").Choices.Add(new StoryChoice("ml_mentor_show_documents", "mentor_handover_0"));
            AddBlock(mentor, "mentor_handover", null, null);
            Last(mentor, "mentor_handover").SelectNext = session =>
                session.State.Has(QuorraEvidencePresentation.PresentedFlag) ? "mentor_read_0" : "mentor_delivery_0";
            AddBlock(mentor, "mentor_read", "mentor_0", null);
            AddBlock(mentor, "mentor", null, "investigation_complete");
            yield return mentor;
            var first = Visit("y_first", "y_first", null, true);
            AddBlock(first, "y_first_after", null, "y_first");
            yield return first;
            var pickup = Visit("y_pickup", "y_pickup", null, true);
            var choice = Last(pickup, "y_pickup");
            choice.Choices.Add(new StoryChoice("ml_deliver", "y_pickup_after_0"));
            AddBlock(pickup, "y_pickup_after", null, "y_complete");
            yield return pickup;
            var second = Visit("y_second", "y_second", null, true);
            AddBlock(second, "y_second_after", null, "y_second");
            yield return second;
            if (Mainline.Catalog.Scripts.ContainsKey("y_pickup1"))
                foreach (var continuation in ContinuationDefinitions()) yield return continuation;
        }

        private static StoryDefinition Visit(string id, string block, string outcome, bool y = false)
        {
            var story = new StoryDefinition { Id = Mainline.Prefix + id, DelayDays = 0,
                StartNode = block + "_0", CreateClient = () => Blueprint(Mainline.Prefix + id, y) };
            AddBlock(story, block, null, outcome);
            story.Nodes[story.StartNode].UseClientGreeting = true;
            return story;
        }

        private static void AddBlock(StoryDefinition story, string block, string next, string outcome)
        {
            var lines = Mainline.Catalog.Scripts[block];
            for (int index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                bool last = index == lines.Count - 1;
                var node = new StoryNode
                {
                    TextKey = line.TextKey, Speaker = line.Speaker,
                    Next = last ? next : block + "_" + (index + 1),
                    Enter = session => Action(line.Before, session),
                    RequiredItems = EvidenceItems(line.Before),
                    AfterText = session => Action(line.After, session),
                    Outcome = last ? outcome : null
                };
                if (last && outcome != null)
                    node.Finish = session =>
                    {
                        Mainline.Mark(outcome);
                        PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
                        Mainline.Tick();
                    };
                story.Nodes.Add(block + "_" + index, node);
            }
        }

        private static StoryNode Last(StoryDefinition story, string block) => story.Nodes[block + "_" + (Mainline.Catalog.Scripts[block].Count - 1)];

        private static string[] EvidenceItems(string action)
        {
            switch (action)
            {
                case "present_drive": return new[] { Id("suspicious_hard_drive") };
                case "present_notebook": return new[] { Id("suspicious_notebook") };
                case "present_iso_evidence": return new[] { Id("suspicious_hard_drive"), Id("iso_metadata") };
                case "present_metadata": return new[] { Id("iso_metadata") };
                default: return null;
            }
        }

        private static StoreClient Blueprint(string id, bool y)
        {
            var client = new StoreClient { identifier = id, displayName = Mainline.Text(y ? "ml_y_name" : "npc_quorra_name"),
                spriteName = y ? MainlinePortrait.SpriteId : QuorraStoryClient.SpriteId,
                bubbleColor = y ? "dark" : "DEFAULT",
                clientIntent = StoreClient.ClientIntent.DIALOGUE, dismissable = false, nonShootable = true };
            StoreClientFactionSetup.InitLowerLevelCitizen(client);
            if (id == Mainline.Prefix + "supplies") client.OnDismiss = CompleteSupplies;
            ModHelper.SetClientSource(client, ModConstants.ModId);
            return client;
        }

        private static void Action(string action, StorySession session)
        {
            if (!session.Current || string.IsNullOrEmpty(action)) return;
            switch (action)
            {
                case "supplies": OpenSupplies(session); break;
                case "guide": MainlineDelivery.Give("guide", Id("ai_research_guide")); break;
                case "formal_card":
                    MainlineDelivery.Give("formal_card", Id("quorra_formal_card"));
                    Mainline.Mark("identity"); break;
                case "log":
                    MainlineDelivery.Give("astar_log", Id("astar_encrypted_log"));
                    Mainline.Mark("investigation_started"); break;
                case "equipment":
                    foreach (string id in MainlineDelivery.MissingEquipment()) MainlineDelivery.Give("equipment_" + id, id);
                    break;
                case "mentor": Mainline.Mark("mentor_revealed"); break;
                case "present_evidence":
                    if (session.State.Has(QuorraEvidencePresentation.PresentedFlag)) break;
                    if (QuorraEvidencePresentation.TryPresent()) session.Flag(QuorraEvidencePresentation.PresentedFlag);
                    else StoryDirector.Report("葵拉任务文件未能摆上柜台：请确认两份原件可取出，且前柜台有足够空位；可再次选择交付。");
                    break;
                case "y_offer0": OpenYOffer(session, 0); break;
                case "y_offer1": OpenYOffer(session, 1); break;
                case "y_card": MainlineDelivery.Give("y_card", Id("y_disguise_card")); break;
                case "y_handover":
                    if (Mainline.Has("y_paid")) break;
                    GameItem item = PlayerStore.Instance.FindAllItem().FirstOrDefault(value => value.identifier == Id("mysterious_data0") && GeneralHelper.IsItemOwned(value));
                    if (item == null) throw new InvalidOperationException("Y pickup item is missing.");
                    item.Destroy();
                    Mainline.Mark("y_paid");
                    PlayerStore.Instance.PayMoney(-Mainline.Catalog.YPayment, true);
                    break;
            }
        }

        private static void OpenSupplies(StorySession session)
        {
            StoreClient client = session.Client;
            client.clientIntent = StoreClient.ClientIntent.BUY;
            client.useClientBudget = true;
            client.dismissable = true;
            int spent = session.State.Values.TryGetValue("spent", out string value) ? int.Parse(value) : 0;
            client.OverrideBudget(Math.Max(0, Mainline.Catalog.SupplyBudget - spent));
            client.willAcceptItem = item => item.IsGameItemType("FOOD") || item.IsGameItemType("HOUSEHOLD_GOOD") ||
                WaterHelper.WillAcceptWater(item, new List<string> { WaterFeatureHelper.BASE_WATER_DISPLAY,
                    WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY, WaterFeatureHelper.PURE_WATER_DISPLAY });
            client.onItemBought = (item, cost) => { spent += cost; session.State.Values["spent"] = spent.ToString(); session.Save(); };
            client.AddBasicDialog();
            client.CompleteClientCreation();
        }

        private static void CompleteSupplies()
        {
            if (!Mainline.Ready) return;
            string id = Mainline.Prefix + "supplies";
            var state = StoryDirector.Read(id);
            state.Complete("supplies", Mainline.Day);
            StoryDirector.Save(id, state);
            Mainline.Mark("supplies");
            Mainline.Tick();
        }

        private static void OpenYOffer(StorySession session, int index)
        {
            string accepted = "y_accepted" + index;
            string next = index == 0 ? "y_first_after_0" : "y_second_after_0";
            StoreClient client = session.Client;
            client.clientIntent = StoreClient.ClientIntent.SELL;
            client.acceptDealDialogue = session.Build(next);
            client.onItemSold = (item, cost) =>
            {
                if (!session.Current || item.identifier != Id("mysterious_encrypted_data" + index) || Mainline.Has(accepted)) return;
                ClearOffer();
                Mainline.Mark(accepted);
                session.State.Node = next;
                session.Save();
                if (index == 0) PlayerStore.Instance.PayMoney(-Mainline.Catalog.YDeposit, true);
            };
            if (Mainline.Has(accepted))
            {
                // A resumed visit starts at the saved post-acceptance node.
                return;
            }
            offerClient = client;
            pendingOffer = () => TryPlaceOffer(session, index);
            TryPlaceOffer(session, index);
        }

        private static void TryPlaceOffer(StorySession session, int index)
        {
            if (!session.Current || Mainline.Has("y_accepted" + index)) return;
            if (PlayerStore.Instance.FindAllItem(isOwn: false).Any(item => item.identifier == Id("mysterious_encrypted_data" + index) && !GeneralHelper.IsItemOwned(item)))
            {
                ClearOffer();
                return;
            }
            GameItem offer = DirectoryMaster.Item(Id("mysterious_encrypted_data" + index));
            offer.SetValue(0);
            // Retry only a failed insertion. A placed offer can leave the front
            // counter while being dragged or weighed without being purchased yet.
            if (PlayerStore.Instance.TryAddDirectSellingItemToTable(offer, ignorePerk: true)) ClearOffer();
        }

        internal static StoreClient Scavenger()
        {
            var client = StoreClientListEvent.CreateFoodBuyerClient();
            client.identifier = Mainline.Prefix + "scavenger";
            client.clientIntent = StoreClient.ClientIntent.SELL;
            client.willAcceptItem = null;
            client.clientBuyingTagList.Clear();
            ClientDialogueCatalog.Apply(client, client.identifier).SetEndAction(() =>
            {
                if (!Mainline.Ready || PlayerStore.Instance.currentClientInstance?.GetClientBlueprint() != client) return;
                foreach (string id in new[] { "suspicious_hard_drive", "suspicious_notebook" })
                    if (!Mainline.Has("scavenger_sold_" + id) && !EmporiumEntry.Instance.frontInvinvElement.childItems.Any(item => item.identifier == Id(id) && !GeneralHelper.IsItemOwned(item)))
                        PlayerStore.Instance.AddDirectSellingItemToTable(Id(id), ignorePerk: true);
            });
            client.onItemSold = (item, cost) => Mainline.Mark("scavenger_sold_" + item.identifier.Substring(ModConstants.ModId.Length + 1));
            client.OnDismiss = () => { if (Mainline.Ready) Mainline.Mark("scavenger"); };
            ModHelper.SetClientSource(client, ModConstants.ModId);
            return client;
        }

        internal static StoreClient WorldVisitor(MainlineVisitor spec)
        {
            StoreClient client;
            switch (spec.Template)
            {
                case "water": client = StoreClientListEvent.CreateGenericWaterBuyer(); break;
                case "medical": client = StoreClientListEvent.CreatePharmacistClient(); break;
                case "food": client = StoreClientListEvent.CreateFoodBuyerClient(); break;
                case "weapons": client = StoreClientListEvent.CreatePanickedShopkeeperBuyer(); break;
                case "electronics": client = ElectronicsEventClients.CreateClient(ElectronicsEventClients.FearAngryId); break;
                default:
                    throw new InvalidOperationException("Unknown world visitor trading template: " + spec.Template);
            }
            Dialogue previous = client.mainDialogue;
            while (previous.nextDialogue != null) previous = previous.nextDialogue;
            var originalEnd = previous.endAction;
            ClientDialogueCatalog.Apply(client, Mainline.Prefix + "visitor_" + spec.Id).SetEndAction(originalEnd);
            ModHelper.SetClientSource(client, ModConstants.ModId);
            return client;
        }

        private static string Id(string local) => ModConstants.ModId + "." + local;
    }
}
