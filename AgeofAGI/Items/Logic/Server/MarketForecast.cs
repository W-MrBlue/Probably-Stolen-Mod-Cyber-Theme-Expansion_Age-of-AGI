using System.Collections.Generic;
using System.Linq;
using AgeOfAgi.Npcs;

namespace AgeOfAgi.Items.Logic.Server
{
    internal static class MarketForecast
    {
        // Restrict forecasts to market tips offered by informants. Never roll
        // the event or create its slip during UI refresh / output probes.
        private static IEnumerable<StoreEventBlueprint> Available()
        {
            var manager = StoreStation.Instance?.storeEventManager;
            if (manager == null) yield break;
            var electronics = ElectronicsEvents.GetAvailableInformation();
            foreach (var entry in StoreEventManager.normalEventBlueprints)
                if ((StoreClientListInformation.informationEventIds.Contains(entry.identifier) ||
                     electronics.Any(spec => spec.Id == entry.identifier)) &&
                    !manager.IsEventOnCooldown(entry.identifier) && !manager.IsEventActive(entry.identifier))
                    yield return entry;
        }

        internal static bool HasCandidate() => Available().Any();

        internal static StoreEvent Roll()
        {
            var candidates = Available().ToArray();
            return candidates.Length == 0 ? null : candidates[RNG.GetRandomInt(0, candidates.Length - 1)].storeEventFunc();
        }
    }
}
