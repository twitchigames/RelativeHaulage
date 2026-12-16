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

    /// <summary>
    /// Picks the next target in order of distance from the ship, one candidate at a time, so a catalogue of any size can be run
    /// through it without building a list. Make one, <see cref="Offer"/> every candidate, then <see cref="TryGet"/> the answer.
    /// </summary>
    public sealed class TargetPicker
    {
        private readonly bool _hasCurrent;
        private readonly int _currentCode;
        private readonly double _currentDistance;
        private readonly int _direction;

        private bool _any, _found;
        private TargetEntry _first, _last, _best;

        /// <param name="hasCurrent">False when nothing is targeted.</param>
        /// <param name="direction">+1 for the next one farther, -1 for the next one nearer.</param>
        public TargetPicker(bool hasCurrent, int currentCode, double currentDistance, int direction)
        {
            _hasCurrent = hasCurrent;
            _currentCode = currentCode;
            _currentDistance = currentDistance;
            _direction = direction;
        }

        public void Offer(int code, double distance)
        {
            var e = new TargetEntry(code, distance);
            if (!_any) { _first = _last = e; _any = true; }
            else
            {
                if (Before(e, _first)) _first = e;
                if (Before(_last, e)) _last = e;
            }
            if (!_hasCurrent) return;

            // Of the entries on the wanted side of the current target, keep the one nearest to it.
            bool onTheRightSide = _direction > 0 ? After(e, _currentDistance, _currentCode) : Before(e, _currentDistance, _currentCode);
            if (!onTheRightSide) return;
            if (!_found || (_direction > 0 ? Before(e, _best) : Before(_best, e))) { _best = e; _found = true; }
        }

        /// <summary>
        /// The code of the target to go to. With no current target, +1 gives the nearest entry and -1 the farthest. At either end it
        /// wraps round to the other. The current target need not have been offered, such as a station farther than the list range: the
        /// step is then from where it would sit in the order. Returns false if nothing was offered.
        /// </summary>
        public bool TryGet(out int code)
        {
            code = 0;
            if (!_any) return false;
            if (_hasCurrent && _found) { code = _best.Code; return true; }
            code = _direction > 0 ? _first.Code : _last.Code;   // no current target, or off the end: wrap
            return true;
        }

        // Order is by distance, then by code so that two entries at the same distance still have a fixed order.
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

    /// <summary>Steps through the targets in order of distance from the ship: next is the next one farther, previous the next one nearer.</summary>
    public static class TargetCycle
    {
        /// <summary>The same as <see cref="TargetPicker"/>, for a list that already exists. Returns false if the list is empty.</summary>
        public static bool Next(IList<TargetEntry> entries, bool hasCurrent, int currentCode, double currentDistance, int direction, out int code)
        {
            var picker = new TargetPicker(hasCurrent, currentCode, currentDistance, direction);
            foreach (TargetEntry e in entries) picker.Offer(e.Code, e.Distance);
            return picker.TryGet(out code);
        }
    }
}
