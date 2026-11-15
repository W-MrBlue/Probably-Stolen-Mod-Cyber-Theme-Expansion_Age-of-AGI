using System;
using System.Collections.Generic;

internal static partial class ModHook
{
    internal static event Action<StoreClientManager> OnGenerateCustomerVeryEarly;
    internal static void RaiseMainlineMorning(StoreClientManager manager) => OnGenerateCustomerVeryEarly?.Invoke(manager);
}

[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal sealed class StorePhoneClient
{
    internal enum PhoneState { NotResponding, Regular }
    internal string dialogFuncId, displayName;
    internal bool dialedBefore;
    internal PhoneState phoneState;
    internal readonly List<string> alias = new();
    internal string GetLocalizedDisplayName() => displayName;
    internal bool ShownInPhoneBook() => phoneState == PhoneState.Regular && dialedBefore;
}

internal static class PhoneClientList
{
    internal static readonly Dictionary<string, Func<StorePhoneClient, Dialogue>> DialogFuncs = new();
}

internal sealed class PhoneUIManager
{
    internal static PhoneUIManager Instance = new();
    internal StorePhoneClient currentPhoneClient;
    internal void HandleCall(long currentNumber) { }
    internal void AutoCall(long number) { }
    internal void StopCall() => currentPhoneClient = null;
    internal void OnPhoneDialogEnd() => currentPhoneClient = null;
    internal void CloseUI() => currentPhoneClient = null;
}

internal sealed partial class PlayerStore
{
    internal readonly Dictionary<long, StorePhoneClient> PhoneClientDict = new();
    internal int StoryCash;
    internal void PayMoney(int amount, bool playRegisterSound = false) => StoryCash -= amount;
    internal void AddDirectSellingItemToTable(string id, bool isOwend = false, bool isStolen = false, bool ignorePerk = false) =>
        AddDirectSellingItemToTable(DirectoryMaster.Item(id), isOwend, isStolen, ignorePerk);
}

internal static class StoreClientListEvent
{
    internal static StoreClient CreateFoodBuyerClient() => Client("FOOD");
    internal static StoreClient CreatePharmacistClient() => Client("MEDICAL");
    internal static StoreClient CreateGenericWaterBuyer()
    {
        var client = Client("WATER");
        client.clientIntent = StoreClient.ClientIntent.SELLNBUY;
        client.willAcceptItem = item => item.IsTag("WATER");
        return client;
    }
    internal static StoreClient CreatePanickedShopkeeperBuyer() => Client("WEAPON");
    private static StoreClient Client(string type)
    {
        var client = new StoreClient { clientIntent = StoreClient.ClientIntent.BUY, Budget = 91, useClientBudget = true,
            displayName = "Fixture native visitor", NativeTemplate = "fixture_event_" + type };
        client.clientBuyingTagList.Add(type);
        client.mainDialogue.NextDialogue().SetText("CLIENT", "fixture_native_tail").SetEndAction(() => client.Introductions++);
        client.acceptDealDialogue = new Dialogue().SetText("CLIENT", "fixture_native_accepted");
        client.acceptDealDialogue.SetStartAction(() => client.OnDealAccepted(client.acceptDealDialogue));
        return client;
    }
}

