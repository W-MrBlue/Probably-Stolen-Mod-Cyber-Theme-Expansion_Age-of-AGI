using System;
using System.Collections.Generic;
using System.Linq;

namespace AgeOfAgi.Npcs.Stories
{
    internal static partial class MainlineStories
    {
        internal static IEnumerable<StoryDefinition> ContinuationDefinitions()
        {
            var pickup = Visit("y_pickup1", "y_pickup1", null, true);
            Last(pickup, "y_pickup1").Choices.Add(new StoryChoice("ml_deliver", "y_pickup1_after_0")
                { Condition = _ => CanGive("mysterious_data1") });
            AddBlock(pickup, "y_pickup1_after", null, "y_complete1");
            pickup.Nodes["y_pickup1_after_0"].Enter = session => ConsumeOnce(session, "y_delivery1", "mysterious_data1");
            yield return pickup;
            var observations = Visit("observations", "observations", null);
            Last(observations, "observations").Next = "observations_after_0";
            AddBlock(observations, "observations_after", null, "observations_visit");
            Action<StorySession> opening = observations.Nodes[observations.StartNode].Enter;
            observations.Nodes[observations.StartNode].Enter = session =>
            {
                opening?.Invoke(session);
                MainlineDelivery.Give("iso_observations", Id("iso_observations"));
                MainlineDelivery.Give("iso_meeting", Id("iso_meeting"));
            };
            Last(observations, "observations").CanAdvance = _ => Mainline.ObservationDocumentsRead;
            yield return observations;

            var iso = Visit("iso_open", "iso_open", null);
            iso.Condition = _ => MainlineDelivery.Owns(Id("suspicious_hard_drive")) && MainlineDelivery.Owns(Id("iso_metadata"));
            Last(iso, "iso_open").Next = "iso_menu";
            var menu = new StoryNode { ChoiceOnly = true };
            iso.Nodes.Add("iso_menu", menu);
            for (int i = 1; i <= 3; i++)
            {
                string block = "iso_question" + i;
                string flag = "question" + i;
                AddBlock(iso, block, null, null);
                menu.Choices.Add(new StoryChoice("ml2_question" + i, block + "_0") { Condition = s => !s.State.Has(flag) });
                Last(iso, block).SelectNext = session =>
                {
                    session.Flag(flag);
                    return Enumerable.Range(1, 3).All(index => session.State.Has("question" + index)) ? "iso_end_0" : "iso_menu";
                };
            }
            AddBlock(iso, "iso_end", null, "iso_revealed");
            yield return iso;
            yield return Visit("y_pressure", "y_pressure", "y_pressure", true);

            var identity = Visit("karina_open", "karina_open", null, true);
            Last(identity, "karina_open").Next = "karina_identity_0";
            AddBlock(identity, "karina_identity", "karina_terms_0", null);
            AddBlock(identity, "karina_terms", null, null);
            identity.Nodes["karina_identity_0"].Blackout = true;
            identity.Nodes["karina_identity_0"].AfterBlackoutDelay = 2f;
            identity.Nodes["karina_identity_0"].Enter = RevealKarina;
            Last(identity, "karina_identity").AfterText = _ =>
            {
                foreach (string document in MainlineContinuation.KarinaDocuments)
                    MainlineDelivery.Give(document, Id(document));
            };
            foreach (string block in new[] { "karina_identity", "karina_terms" })
                foreach (var node in identity.Nodes.Where(pair => pair.Key.StartsWith(block + "_", StringComparison.Ordinal)))
                    node.Value.PrepareClient = PrepareKarina;
            var terms = Last(identity, "karina_terms");
            terms.RefreshChoices = true;
            terms.MissingChoiceTextKey = "ml2_karina_need_drive";
            terms.Choices.Add(new StoryChoice("ml2_give_karina", "karina_accept_0") { Condition = _ => CanHoldDrive() });
            terms.Choices.Add(new StoryChoice("ml2_refuse", "karina_refuse_0") { Condition = _ => CanHoldDrive() });
            terms.Choices.Add(new StoryChoice("ml2_give_quorra", "karina_quorra_0") { Condition = _ => Mainline.Has("drive_quorra") });
            foreach (string branch in new[] { "accept", "refuse", "quorra" })
            {
                string outcome = branch == "accept" ? "drive_karina" : branch == "refuse" ? "karina_refused" : "quorra_route";
                string block = "karina_" + branch;
                AddBlock(identity, block, null, outcome);
                identity.Nodes[block + "_0"].PrepareClient = PrepareKarina;
                identity.Nodes[block + "_0"].Enter = session =>
                {
                    RevealKarina(session);
                    if (branch == "accept") ConsumeOnce(session, "drive_given", "suspicious_hard_drive");
                };
            }
            yield return identity;
            var courier = Visit("quorra_courier", "quorra_courier", "quorra_courier");
            courier.CreateClient = () =>
            {
                var client = Blueprint(courier.Id, false);
                client.spriteName = SpriteDict.GetCourrierSpriteName();
                client.displayName = Mainline.Text("ml2_courier_name");
                return client;
            };
            Last(courier, "quorra_courier").AfterText = _ =>
            {
                for (int i = 0; i < 7; i++)
                    MainlineDelivery.Give("iso_communication" + i, Id("iso_communication" + i));
            };
            yield return courier;
            foreach (string block in new[] { "night_rescue", "night_drive", "night_research", "night_metadata", "night_quorra_end", "night_karina_end" })
                yield return NightDefinition(block);
        }

        private static StoryDefinition NightDefinition(string block)
        {
            var story = new StoryDefinition { Id = Mainline.Prefix + block, StartNode = block + "_0", DelayDays = 0,
                CreateClient = () =>
                {
                    var client = Blueprint(Mainline.Prefix + block, false);
                    client.spriteName = NightShiftClient.SpriteId;
                    client.displayName = Mainline.Text("night_shift_name");
                    client.bubbleColor = "upper";
                    return client;
                },
                Condition = _ => PlayerStore.Instance.currentClientInstance?.GetClientBlueprint()?.identifier != NightShiftClient.ClientId };
            AddBlock(story, block, null, block == "night_rescue" ? "night_rescue_done" : block);
            if (block == "night_research")
            {
                Last(story, block).Outcome = null;
                Last(story, block).Finish = null;
                Last(story, block).Next = "night_research_after_0";
                Last(story, block).AfterText = _ => MainlineDelivery.Give("iso_proposal", Id("iso_proposal"));
                AddBlock(story, "night_research_after", null, "night_research");
                Last(story, "night_research_after").AfterText = _ => MainlineDelivery.Give("intrusion_analyzer", Id("intrusion_analyzer"));
            }
            if (block == "night_rescue" || block == "night_research") story.Nodes[story.StartNode].UseClientGreeting = true;
            return story;
        }

        private static bool CanHoldDrive() => !Mainline.Has("drive_quorra") && MainlineDelivery.FindOwned("suspicious_hard_drive") is GameItem item &&
            item.MayRemove() && item.MaxNumRemove() >= 1;

        private static bool CanGive(string localId) => MainlineDelivery.FindOwned(localId) is GameItem item && item.MayRemove() && item.MaxNumRemove() >= 1;

        private static void ConsumeOnce(StorySession session, string flag, string itemId)
        {
            if (session.State.Has(flag)) return;
            GameItem item = MainlineDelivery.FindOwned(itemId);
            if (item == null || !item.MayRemove() || item.MaxNumRemove() < 1)
                throw new InvalidOperationException("Story handover requires an accessible original: " + itemId);
            // Story objects are singular. Persist completion before the post-handover dialogue can resume.
            item.Destroy();
            session.Flag(flag);
        }

        private static void PrepareKarina(StorySession session)
        {
            session.Client.spriteName = MainlinePortrait.KarinaSpriteId;
            session.Client.displayName = Mainline.Text("ml2_karina_name");
        }

        private static void RevealKarina(StorySession session)
        {
            PrepareKarina(session);
            StoreUIManager.Instance.clientGameObject.image.sprite = SpriteDict.Instance.GetSprite(MainlinePortrait.KarinaSpriteId);
        }

        internal static void AttachNightShift(StoreClient client, Dialogue greetingTail, bool debug)
        {
            if (debug || !Mainline.Ready || !Mainline.Catalog.Scripts.ContainsKey("night_drive")) return;
            Action previous = greetingTail.startAction;
            greetingTail.SetStartAction(() =>
            {
                previous?.Invoke();
                if (!Mainline.Ready || PlayerStore.Instance.currentClientInstance?.GetClientBlueprint() != client) return;
                MainlineContinuation.Tick();
                string block = NightBlock();
                if (block == null) return;
                var story = NightDefinition(block);
                // This is an extension of a supplier visit: retain the native supplier and its stock.
                Last(story, block).Finish = _ => { Mainline.Mark(block); Mainline.Tick(); };
                var saved = StoryDirector.Read(story.Id);
                saved.Arm(Mainline.Day);
                StoryDirector.Save(story.Id, saved);
                greetingTail.nextDialogue = new StorySession(story, saved, client).Build(string.IsNullOrEmpty(saved.Node) ? story.StartNode : saved.Node);
            });
        }

        private static string NightBlock()
        {
            var state = Mainline.Read();
            foreach (var edge in new[] { ("night_quorra_end", "quorra_route"), ("night_karina_end", "drive_karina"),
                ("night_metadata", "y_pressure"), ("night_drive", "y_complete1") })
            {
                if (state.Has(edge.Item1) || !state.Due(edge.Item2, Mainline.Day, 2)) continue;
                if (edge.Item1 == "night_drive" && (!MainlineDelivery.Owns(Id("suspicious_hard_drive")) || !MainlineDelivery.Owns(Id("suspicious_notebook")))) continue;
                if (edge.Item1 == "night_metadata" && !MainlineDelivery.Owns(Id("iso_metadata"))) continue;
                return edge.Item1;
            }
            return null;
        }
    }
}
