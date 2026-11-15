using System;
using System.Collections.Generic;
using System.Linq;

public sealed class StoreEvent
{
    internal enum EventType { NORMALE, THREAT, COSMETIC, INNATE }
    internal enum EventArea { UPPER, LOWER, ALL }
    internal string identifier, newsName, displayName, newsDescription, addClientFromEventActionId;
    internal int duration, importance;
    internal int startDay, totalDuration;
    internal bool IsPriority;
    internal EventType eventType;
    internal EventArea eventArea;
    internal readonly List<NegociationData> negociationDatas = new List<NegociationData>();
    internal int SlipCount, SlipDaysUntil;
    internal StoreEvent CreateAndAddSlip(int timer)
    {
        SlipCount++;
        SlipDaysUntil = timer;
        return this;
    }
}

public sealed class StoreEventBlueprint
{
    internal readonly Func<StoreEvent> storeEventFunc;
    internal readonly int odd;
    internal readonly string identifier;

    internal StoreEventBlueprint(Func<StoreEvent> storeEventFunc, int odd, string identifier)
    {
        this.storeEventFunc = storeEventFunc;
        this.odd = odd;
        this.identifier = identifier;
    }
}

public sealed class NegociationData
{
    internal readonly string itemType, publicDisplay, reason, identifier;
    internal readonly int value;

    internal NegociationData(string itemType, int value, string publicDisplay, string displayName)
    {
        this.itemType = itemType;
        this.value = value;
        this.publicDisplay = publicDisplay;
        reason = displayName;
        identifier = Guid.NewGuid().ToString();
    }
}

internal sealed class StoreEventManager
{
    internal static readonly List<StoreEventBlueprint> normalEventBlueprints = new List<StoreEventBlueprint>();
    internal readonly List<StoreEvent> Activated = new List<StoreEvent>();
    internal readonly List<(StoreEvent Event, int DaysUntil, bool IsKnown)> Queued = new();
    internal readonly Dictionary<string, int> eventTracker = new();
    internal void OnDayStart() { }
    internal int BlackoutChecks;
    internal bool BlackoutActiveOnCheck;
    internal void CheckBlackOutEvent() { BlackoutChecks++; BlackoutActiveOnCheck = IsBlackoutEventActive(); }
    internal bool IsEventActive(string id) => Activated.Any(storeEvent => storeEvent.identifier == id);
    internal List<StoreEvent> GetActiveEvents() => Activated.ToList();
    internal List<StoreEvent> GetActiveEventOnDay(int day, bool excludeCosmetic = true, bool excludeUnknown = true) =>
        Activated.Where(storeEvent => (!excludeCosmetic || storeEvent.eventType != StoreEvent.EventType.COSMETIC) &&
            day >= storeEvent.startDay && day < storeEvent.startDay + storeEvent.totalDuration).ToList();
    internal bool IsBlackoutEventActive()
    {
        bool result = IsEventActive("stationWideBlackout") || IsEventActive("powerShortage");
        AgeOfAgi.Npcs.Stories.MainlineBlackoutPatch.Postfix(this, ref result);
        return result;
    }
    internal bool IsEventOnCooldown(string id) => eventTracker.TryGetValue(id, out int days) && days > 0;
    internal void QueueFuturEvent(StoreEvent storeEvent, int day, bool IsKnown) => Queued.Add((storeEvent, day, IsKnown));
    internal void ActivateEvent(StoreEvent storeEvent, bool debugLog = false, bool force = false)
    {
        storeEvent.startDay = StoreStation.Instance.dayCounter;
        storeEvent.totalDuration = storeEvent.duration;
        Activated.Add(storeEvent);
    }
}

internal static class StoreClientListInformation
{
    internal static readonly List<Action<StoreClient>> informationList = new();
    internal static readonly List<int> informationListProba = new();
    internal static readonly List<string> informationEventIds = new();
    internal static bool HasAvailableInformation() => false;
    internal static void HandleInformationDialog(StoreClient storeClient) { }
}

internal static class StoreEventActionDict
{
    internal static readonly Dictionary<string, Action> actions = new Dictionary<string, Action>();
}
