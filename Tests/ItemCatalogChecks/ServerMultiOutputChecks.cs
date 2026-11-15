using System;
using System.Linq;
using AgeOfAgi;
using AgeOfAgi.Items;
using AgeOfAgi.Items.Catalogs;
using AgeOfAgi.Items.Logic.AiModel;
using AgeOfAgi.Items.Logic.Gpu;
using AgeOfAgi.Items.Logic.Server;

internal static partial class ServerProductionChecks
{
    private static void CheckMultiOutput(System.Collections.Generic.IReadOnlyList<ItemDefinition> definitions, ItemRegistration registration)
    {
        string csv = ModHelper.ReadModFileText(ModConstants.ModId, EncryptedItemCatalog.CatalogPath);
        var table = CsvFixture.Parse(csv);
        table.Rows[0]["work"] = "7.5";
        table.Rows[0]["output_item_id"] = "age_of_agi.btc_normal;age_of_agi.btc_rare";
        try
        {
            ModHelper.FileOverrides[EncryptedItemCatalog.CatalogPath] = table.ToString();
            registration.Register(new ModItemDirectory(), definitions);
            var rig = new Rig();
            GpuTestState.SetReal(rig.Gpu.childItems.Single(), compute: 10000);
            var source = DirectoryMaster.Item(ServerProduction.NormalInputId); Put(rig.Input, source);
            var blocker = new GameItem { Id = "fixture_blocker" };
            blocker.SetShape(new GridShapeBuilder().SetData(Enumerable.Repeat((byte)1, 15).Concat(new byte[] { 0 }).ToArray(), 4));
            rig.Output.UncheckedAccept(blocker);
            rig.Night(1);
            Assert(!source.Destroyed && rig.Output.childItems.Count == 1 && Energy(rig) == 1000 &&
                AiModelState.GetCurrentDurability(rig.Model.childItem) == 12,
                "Two outputs sharing the final free cell cannot consume source, power, or AI wear.");
            blocker.Destroy();
            rig.Output.AfterAccept = _ => rig.Output.RejectTransfer = true;
            rig.Night(2);
            Assert(!source.Destroyed && rig.Output.childItems.Count == 0 && Energy(rig) == 1000 &&
                AiModelState.GetCurrentDurability(rig.Model.childItem) == 12,
                "A second-output insertion failure rolls back the first output before consuming the recipe.");
            rig.Output.AfterAccept = null; rig.Output.RejectTransfer = false;
            rig.Night(3);
            Assert(source.Destroyed && rig.Output.childItems.Select(item => item.identifier).OrderBy(id => id)
                .SequenceEqual(new[] { "age_of_agi.btc_normal", "age_of_agi.btc_rare" }) &&
                AiModelState.GetCurrentDurability(rig.Model.childItem) == 11,
                "A multi-output recipe consumes one source and one AI use after both outputs arrive.");

            table.Rows[0]["work"] = "10000";
            ModHelper.FileOverrides[EncryptedItemCatalog.CatalogPath] = table.ToString();
            registration.Register(new ModItemDirectory(), definitions);
            var partial = new Rig(); Put(partial.Input, DirectoryMaster.Item(ServerProduction.NormalInputId)); partial.Night(1);
            Assert(partial.State().AdditionalOutputItemIds.SequenceEqual(new[] { "age_of_agi.btc_rare" }) && partial.State().Progress > 0,
                "Partial tasks freeze their complete output list in saved state.");
            var restored = Restore(partial);
            GpuTestState.SetReal(restored.Gpu.childItems.Single(), compute: 100000);
            restored.Night(2);
            Assert(restored.Output.childItems.Count == 2 && AiModelState.GetCurrentDurability(restored.Model.childItem) == 11,
                "A current-format restored multi-output task delivers both products with one durability charge.");
        }
        finally
        {
            ModHelper.FileOverrides.Remove(EncryptedItemCatalog.CatalogPath);
            registration.Register(new ModItemDirectory(), definitions);
        }
        Console.WriteLine("PASS: multi-output space reservation without probe callbacks, atomic insertion rollback, single consumption and saved output-list restore.");
    }
}
