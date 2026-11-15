using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfAgi;
using AgeOfAgi.Items;
using AgeOfAgi.Items.Catalogs;
using AgeOfAgi.Items.Helpers;
using AgeOfAgi.Items.Logic.AiModel;
using AgeOfAgi.Items.Logic.NetworkSwitch;
using AgeOfAgi.Items.Logic.Server;

internal static partial class ServerProductionChecks
{
    private static void CheckEncryptedNetworkRequirements(IReadOnlyList<ItemDefinition> definitions, ItemRegistration registration)
    {
        var table = CsvFixture.Parse(ModHelper.ReadModFileText(ModConstants.ModId, EncryptedItemCatalog.CatalogPath));
        table.Rows[0]["work"] = "80.5";
        table.Rows[0]["output_item_id"] = "age_of_agi.btc_normal;age_of_agi.btc_rare";
        table.Rows[0]["required_switch_upgrades"] = "2;3";
        try
        {
            ModHelper.FileOverrides[EncryptedItemCatalog.CatalogPath] = table.ToString();
            registration.Register(new ModItemDirectory(), definitions);
            var rig = new Rig();
            var source = DirectoryMaster.Item(ServerProduction.NormalInputId);
            Put(rig.Input, source);
            int energy = Energy(rig);
            float durability = AiModelState.GetCurrentDurability(rig.Model.childItem);
            int day = 1;
            void CheckBlocked()
            {
                rig.Night(day++);
                Assert(rig.State().RequiredSwitchUpgradesMask == 12 && rig.State().IsValid() && rig.State().Progress == 0 &&
                    Energy(rig) == energy && AiModelState.GetCurrentDurability(rig.Model.childItem) == durability &&
                    rig.Output.childItems.Count == 0 && !source.Destroyed &&
                    rig.Machine.GetTagReadonly(ServerState.StatusTag).GetString() == "server_network_upgrades_required",
                    "A missing switch or missing required upgrade blocks decoding and displays its status without fees or consumption.");
            }
            CheckBlocked();
            var net = DirectoryMaster.Item(NetworkSwitchUpgrades.SwitchId);
            Put(rig.Network, net);
            foreach (int mask in new[] { 0, 1 << NetworkSwitchUpgrades.NetworkAccessUpgrade,
                1 << NetworkSwitchUpgrades.PacketDisguiseUpgrade, 3 })
            {
                net.ModifyTag(NetworkSwitchUpgrades.UpgradesTag, tag => tag.Enable().SetInt(mask));
                CheckBlocked();
            }
            var tooltip = new RichTextBuilder();
            ServerHelper.CreateTooltip(tooltip, rig.Machine);
            Assert(tooltip.Lines.Any(line => line.Text == ModHelper.GetLocalized(ModConstants.ModId, "server_network_upgrades_required")),
                "The server tooltip shows the same localized missing-network status as the machine.");

            net.ModifyTag(NetworkSwitchUpgrades.UpgradesTag, tag => tag.Enable().SetInt(12));
            rig.Night(day++);
            float progress = rig.State().Progress;
            energy = Energy(rig);
            Assert(progress > 0 && energy < 1000, "Both installed upgrades allow normal decoding work.");
            net.ModifyTag(NetworkSwitchUpgrades.UpgradesTag, tag => tag.Enable().SetInt(1 << NetworkSwitchUpgrades.NetworkAccessUpgrade));
            rig.Night(day++);
            Assert(rig.State().Progress == progress && Energy(rig) == energy &&
                AiModelState.GetCurrentDurability(rig.Model.childItem) == durability,
                "Losing a required upgrade pauses an active task without losing progress, energy or model uses.");

            table.Rows[0]["required_switch_upgrades"] = "";
            ModHelper.FileOverrides[EncryptedItemCatalog.CatalogPath] = table.ToString();
            registration.Register(new ModItemDirectory(), definitions);
            var restored = Restore(rig);
            restored.Night(day++);
            Assert(restored.State().RequiredSwitchUpgradesMask == 12 && restored.State().Progress == progress && Energy(restored) == energy,
                "Current-format saves retain the active recipe's network requirements even if the table changes.");
            Install(net, NetworkSwitchUpgrades.PacketDisguiseUpgrade);
            restored.Finish(startDay: day);
            Assert(restored.Output.childItems.Count == 2 && source.Destroyed &&
                NetworkSwitchUpgrades.GetUpgradeMask(net) == 12 && ReferenceEquals(restored.Network.childItem, net) &&
                AiModelState.GetCurrentDurability(restored.Model.childItem) == durability - 1,
                "Restoring the upgrade resumes decoding and delivers both files with one source and one AI use, preserving the switch upgrades.");
            var unrestricted = new Rig();
            Put(unrestricted.Input, DirectoryMaster.Item(ServerProduction.NormalInputId));
            unrestricted.Night(day + 20);
            Assert(unrestricted.State().Progress > 0 && unrestricted.State().RequiredSwitchUpgradesMask == 0,
                "Recipes with an empty network requirement continue to work without a switch.");
        }
        finally
        {
            ModHelper.FileOverrides.Remove(EncryptedItemCatalog.CatalogPath);
            registration.Register(new ModItemDirectory(), definitions);
        }
        Console.WriteLine("PASS: configured decoding switch upgrades, visible pause reasons, resource conservation, current-state restore and resumption.");
    }
}
