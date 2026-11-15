using System;
using System.Collections.Generic;
using AgeOfAgi.Items.Catalogs;
using Newtonsoft.Json;

namespace AgeOfAgi.Npcs.Stories
{
    internal sealed class MainlineCatalog
    {
        public Dictionary<string, List<MainlineLine>> Scripts = new Dictionary<string, List<MainlineLine>>();
        public List<MainlineNews> News = new List<MainlineNews>();
        public List<MainlineVisitor> Visitors = new List<MainlineVisitor>();
        public int SupplyBudget = 1200;
        public int YDeposit = 500;
        public int YPayment = 1500;

        internal static MainlineCatalog Load()
        {
            var catalog = JsonConvert.DeserializeObject<MainlineCatalog>(CatalogCsvReader.ReadModFile("Npcs/Data/mainline.json"));
            if (catalog == null || catalog.Scripts == null || catalog.News == null || catalog.Visitors == null ||
                catalog.SupplyBudget < 0 || catalog.YDeposit < 0 || catalog.YPayment < 0)
                throw new InvalidOperationException("Invalid mainline configuration.");
            foreach (var script in catalog.Scripts)
                if (script.Value.Count == 0) throw new InvalidOperationException("Empty mainline script: " + script.Key);
            foreach (var news in catalog.News)
                if (news.Day < 0 || news.Duration < 1 || news.Modifiers == null)
                    throw new InvalidOperationException("Invalid mainline news: " + news.Id);
            return catalog;
        }
    }

    internal sealed class MainlineLine
    {
        public string Speaker = "CLIENT";
        public string TextKey = "";
        public string Before = "";
        public string After = "";
    }

    internal sealed class MainlineNews
    {
        public string Id = "", TitleKey = "", BodyKey = "";
        public string ShortNameKey = "";
        public int Day = 0, Duration = 1;
        public Dictionary<string, int> Modifiers = new Dictionary<string, int>();
    }

    internal sealed class MainlineVisitor
    {
        public string Id = "", Template = "";
        public int FromDay = 0, ThroughDay = 0;
    }
}
