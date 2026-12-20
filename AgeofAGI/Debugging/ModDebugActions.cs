using AgeOfAgi.Items.Logic.ComplexData;
using AgeOfAgi.Items.Logic.AiModel;
using AgeOfAgi.Items.Logic.Compiler;
using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfAgi.Items;
using AgeOfAgi.Items.Definitions;
using AgeOfAgi.Items.Helpers;
using AgeOfAgi.Npcs;

namespace AgeOfAgi.Debugging
{
    internal static class ModDebugActions
    {
        internal const string FastGrowerDnaActionName = "Spawn complex_data (Fast Grower)";
        internal const string MainlineHandoverItemsActionName = "生成任务交付物品（补齐主线所需）";

        internal static void Register(IReadOnlyList<ItemDefinition> definitions)
        {
            Unregister();
            ModDebugMenu.Characters.Add(
                "Spawn enterprise_computing_service", () => DataBuyers.QueueDebug(DataBuyers.EnterpriseId));
            foreach (string id in new[] { ElectronicsMarket.ScavengerBuyerId, ElectronicsMarket.RepairBuyerId,
                ElectronicsMarket.UpperBuyerId, ElectronicsMarket.SecondhandBuyerId,
                ElectronicsMarket.SellerId, ElectronicsMarket.AdvancedSellerId, ElectronicsSalvageSellers.ScavengerId,
                ElectronicsSalvageSellers.PettyThiefId, ElectronicsSalvageSellers.ThiefId,
                ElectronicsMarket.DishonestSellerId, ElectronicsSalvageSellers.DishonestScavengerId,
                ElectronicsMarket.GpuSupplierId })
                ModDebugMenu.Characters.Add(
                    id == ElectronicsMarket.DishonestSellerId ? "召唤不诚实电子卖家（队首）" :
                        "Spawn " + id.Substring(ModConstants.ModId.Length + 1), () => ElectronicsMarket.QueueDebug(id));
            ModDebugMenu.Characters.Add(
                NightShiftClient.DebugActionName, () => { NightShiftClient.QueueDebug(); });
            ModDebugMenu.Characters.Add(
                ElectronicsTrader.DebugActionName, () => { ElectronicsTrader.Supplier.QueueDebug(); });
            ModDebugMenu.Items.Add(
                NightShiftClient.ClaimActionName, NightShiftClient.ClaimGifts);
            ModDebugMenu.Stories.Add(
                QuorraStoryClient.DebugActionName, () => { QuorraStoryClient.QueueFirst(); });
            ModDebugMenu.Stories.Add(
                Npcs.Stories.Mainline.YFirstDebugActionName, () => { Npcs.Stories.Mainline.QueueYFirstDebug(); });
            RegisterMainlineVisits();
            ModDebugMenu.Stories.Add(MainlineHandoverItemsActionName, () => SpawnMainlineHandoverItems(definitions));
            ModDebugMenu.Stories.Add(
                Story.QuorraDocuments.ClaimActionName, Story.QuorraDocuments.DeliverPending);
            foreach (ItemDefinition definition in definitions)
            {
                if (ItemDefinition.IsRetired(definition.ItemId)) continue;
                // Item IDs stay unique even when several variants share the same sprite.
                ModDebugMenu.Items.Add(
                    "Spawn " + definition.ItemId.Substring(ModConstants.ModId.Length + 1),
                    () => SpawnItem(definition.ItemId));
                if (definition.ItemId == ComplexDataState.ItemId)
                {
                    ModDebugMenu.Items.Add(
                        FastGrowerDnaActionName, SpawnFastGrowerDna);
                }
            }
            foreach (StoreEventBlueprint blueprint in StoreEventManager.normalEventBlueprints)
            {
                if (blueprint?.identifier == null || !blueprint.identifier.StartsWith(ModConstants.ModId + ".", StringComparison.Ordinal)) continue;
                ModDebugMenu.Events.Add("Spawn " + blueprint.identifier.Substring(ModConstants.ModId.Length + 1), () =>
                {
                    if (ElectronicsEvents.Ready && PlayerStore.HasInstance && StoreStation.Instance?.storeEventManager != null)
                        StoreStation.Instance.storeEventManager.ActivateEvent(blueprint.storeEventFunc(), debugLog: true);
                });
            }
            foreach (ModDebugMenu menu in ModDebugMenu.All)
                ModHelper.AddDebugFunction(ModConstants.ModId, ModHelper.DEBUG_CATEGORY_SPAWN, menu.Title, menu.Open);
        }

        internal static void Unregister()
        {
            ModHelper.RemoveDebugFunctions(ModConstants.ModId);
            foreach (ModDebugMenu menu in ModDebugMenu.All) menu.Clear();
        }

        private static void RegisterMainlineVisits()
        {
            foreach (var visit in new[]
            {
                ("scavenger", "拾荒者·可疑硬盘与日志本"),
                ("supplies", "葵拉·购买生活用品"),
                ("guide_visit", "葵拉·赠送研究指南"),
                ("investigation", "葵拉·投毒调查委托"),
                ("mentor", "葵拉·博士失踪之谜"),
                ("y_pickup", "Y·第一单验收"),
                ("y_second", "Y·第二次委托"),
                ("y_pickup1", "Y·第二单验收"),
                ("night_drive", "夜班·查看硬盘与手记"),
                ("observations", "葵拉·ISO早期观察记录"),
                ("night_research", "夜班·调查结果与侵入分析器"),
                ("iso_open", "葵拉·ISO真相与三问"),
                ("y_pressure", "Y·回收资产施压"),
                ("night_metadata", "夜班·查看未知元数据"),
                ("karina_open", "卡琳娜·身份揭露与最终选择"),
                ("night_quorra_end", "夜班·葵拉路线收尾"),
                ("night_karina_end", "夜班·卡琳娜路线收尾"),
                ("night_rescue", "夜班·救援路线收尾")
            })
            {
                string id = Npcs.Stories.Mainline.Prefix + visit.Item1;
                ModDebugMenu.Stories.Add("召唤" + visit.Item2 + "（队首）",
                    () => { Npcs.Stories.Mainline.QueueVisitDebug(id); });
            }
            foreach (var visitor in new[]
            {
                ("water", "维生事故·求购水"),
                ("medical", "维生事故·求购医疗用品"),
                ("food", "农场停摆·求购食物"),
                ("weapons", "治安担忧·求购武器"),
                ("electronics", "设备不可靠·出售电子设备"),
                ("doubt", "质疑Astar"),
                ("blame", "责备改造体"),
                ("trust", "信任Astar"),
                ("secret", "猜测Astar秘密研究"),
                ("revolt", "猜测AI暴乱"),
                ("contradiction", "质疑Astar说法"),
                ("heiress", "声讨公司千金")
            })
            {
                string id = visitor.Item1;
                ModDebugMenu.Stories.Add("召唤新闻访客·" + visitor.Item2 + "（队首）",
                    () => { Npcs.Stories.Mainline.QueueWorldVisitorDebug(id); });
            }
        }

        private static void SpawnMainlineHandoverItems(IReadOnlyList<ItemDefinition> definitions)
        {
            LoadedMod mod = ModLoader.Mods.Find(candidate => candidate.Manifest.ID == ModConstants.ModId && candidate.IsEnabled);
            if (mod == null) return;
            var log = new ModLog(mod.Manifest);
            if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null)
            {
                log.Warning("生成任务交付物品需要先进入游戏。");
                return;
            }
            int spawned = 0, existing = 0;
            var blocked = new List<string>();
            foreach (var definition in definitions.Where(value => value.Kind == "story_item" || value.Kind == "story_document"))
            {
                string id = definition.ItemId;
                if (Npcs.Stories.MainlineDelivery.Owns(id))
                {
                    existing++;
                    continue;
                }
                GameItem item = ModHelper.SpawnItem(id);
                bool placed = false;
                try
                {
                    GeneralHelper.SetItemOwned(item);
                    Items.Logic.Story.StoryItemProtection.Bind(item);
                    if (GraphUtils.CanAccept(EmporiumEntry.Instance.invElement, item))
                        placed = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, item) == 0;
                    if (!placed) placed = Npcs.Stories.MainlineDelivery.TryPlace(item);
                    if (placed) spawned++;
                    else blocked.Add(id);
                }
                finally { if (!placed) item.Destroy(); }
            }
            log.Log($"任务交付物品：已在仓库或前柜台生成{spawned}件，已有{existing}件。");
            if (blocked.Count > 0)
                log.Warning("前柜台及仓库空间不足或已锁定，腾出空间后再次点击补齐：" + string.Join("、", blocked));
        }

        private static void SpawnFastGrowerDna()
        {
            PlantTrait trait = PlantTraitRegistry.Get(PlantTraitList.FAST_GROWER)
                ?? throw new InvalidOperationException("The native Fast Grower plant trait is unavailable.");
            GameItem item = ModHelper.SpawnItem(ComplexDataState.ItemId);
            try
            {
                ComplexDataState.Write(item, trait);
                ModHelper.MoveItemToInventory(item);
            }
            catch
            {
                item.Destroy();
                throw;
            }
        }

        private static void SpawnItem(string itemId)
        {
            GameItem item = ModHelper.SpawnItem(itemId);
            if (itemId == AiModelState.UntrainedId)
            {
                AiModelState.Apply(item, new AiModelAttributes(
                    AiTaskTypes.Computing, 1000f, 2,
                    20f, 5f, 250));
            }
            else if (itemId == AiModelState.TrainedId)
            {
                AiModelState.ApplyTrained(item, AiTaskTypes.Computing, 2, 20, 10);
            }
            ModHelper.MoveItemToInventory(item);
        }
    }
}
