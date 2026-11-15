using System;
using System.Collections.Generic;

namespace AgeOfAgi.Npcs.Stories
{
    internal sealed class MainlineState
    {
        public int UnlockDay = -1;
        public Dictionary<string, int> Days = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, string> PendingItems = new Dictionary<string, string>(StringComparer.Ordinal);
        public HashSet<string> Delivered = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> Published = new HashSet<string>(StringComparer.Ordinal);

        internal int StoryDay(int day) => UnlockDay < 0 ? 0 : day - UnlockDay;
        internal bool Has(string flag) => Days.ContainsKey(flag);
        internal bool Mark(string flag, int day)
        {
            if (Has(flag)) return false;
            Days.Add(flag, day);
            return true;
        }
        internal bool Due(string flag, int day, int delay = 0) => Days.TryGetValue(flag, out int start) && day >= (long)start + delay;
    }
}
