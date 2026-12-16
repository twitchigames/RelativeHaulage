using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>One thing that can be targeted, with its distance from the ship. A star is stored as its index and a station as -1 - its index.</summary>
    public struct TargetEntry
    {
        public int Code;
        public double Distance;
        public TargetEntry(int code, double distance) { Code = code; Distance = distance; }
    }

    /// <summary>Steps through the targets in order of distance from the ship: next is the next one farther, previous the next one nearer.</summary>
    public static class TargetCycle
    {
        /// <summary>
        /// The target after the current one in the given direction (+1 farther, -1 nearer). With no current target, +1 gives the nearest
        /// entry and -1 the farthest. At either end it wraps round to the other. The current target need not be in the list, such as a
        /// station farther than the list range: the step is then from where it would sit in the order.
        /// Returns false if the list is empty.
        /// </summary>
        public static bool Next(IList<TargetEntry> entries, bool hasCurrent, int currentCode, double currentDistance, int direction, out int code)
        {
            code = 0;
            if (entries.Count == 0) return false;

            // Order is by distance, then by code so that two entries at the same distance still have a fixed order.
            bool found = false;
            TargetEntry best = default(TargetEntry), first = entries[0], last = entries[0];
            foreach (TargetEntry e in entries)
            {
                if (Before(e, first)) first = e;
                if (Before(last, e)) last = e;
                if (!hasCurrent) continue;
                bool onTheRightSide = direction > 0 ? After(e, currentDistance, currentCode) : Before(e, currentDistance, currentCode);
                if (!onTheRightSide) continue;
                // Of those on that side, the nearest one to the current target.
                if (!found || (direction > 0 ? Before(e, best) : Before(best, e))) { best = e; found = true; }
            }

            if (!hasCurrent) { code = direction > 0 ? first.Code : last.Code; return true; }
            if (found) { code = best.Code; return true; }
            code = direction > 0 ? first.Code : last.Code;   // off the end: wrap
            return true;
        }

        private static bool Before(TargetEntry a, TargetEntry b)
        {
            return a.Distance < b.Distance || (a.Distance == b.Distance && a.Code < b.Code);
        }

        private static bool Before(TargetEntry a, double distance, int code)
        {
            return a.Distance < distance || (a.Distance == distance && a.Code < code);
        }

        private static bool After(TargetEntry a, double distance, int code)
        {
            return a.Distance > distance || (a.Distance == distance && a.Code > code);
        }
    }
}
