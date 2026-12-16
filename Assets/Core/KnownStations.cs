using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The stations the player has found out about, in the order they were found. This is the list on the Pings page.
    /// The hand-made stations are known from the start. Others join when the ship comes within the list range of them, or when
    /// their star is targeted, and stay known after that. A station the player removes is not found again by flying past, only
    /// by targeting its star.
    /// </summary>
    public sealed class KnownStations
    {
        private readonly List<int> _order = new List<int>();
        private readonly HashSet<int> _known = new HashSet<int>();
        private readonly HashSet<int> _forgotten = new HashSet<int>();
        private readonly List<int> _scratch = new List<int>();

        /// <summary>False until <see cref="Reset"/> has been called since the last <see cref="Clear"/>.</summary>
        public bool Ready { get; private set; }

        public int Count { get { return _order.Count; } }

        /// <summary>The known stations, oldest first.</summary>
        public IReadOnlyList<int> Indices { get { return _order; } }

        public bool Contains(int stationIndex) { return _known.Contains(stationIndex); }

        /// <summary>Know nothing, and wait for <see cref="Reset"/>.</summary>
        public void Clear()
        {
            _order.Clear();
            _known.Clear();
            _forgotten.Clear();
            Ready = false;
        }

        /// <summary>Start again knowing only the hand-made stations, the ones that were there from the start.</summary>
        public void Reset(StationCatalogue stations)
        {
            Clear();
            Ready = true;
            if (stations == null) return;
            for (int i = 0; i < stations.Count; i++) if (stations[i].FoundedYears <= 0.0) Learn(i);
        }

        /// <summary>
        /// Learn the stations at a star, including any the player had removed. Returns how many stations the star has, known
        /// already or not. With a ship, only stations founded by the ship's galaxy time count.
        /// </summary>
        public int LearnAtStar(StationCatalogue stations, int starIndex, ShipState ship)
        {
            int found = 0;
            IList<int> at = ship != null ? (IList<int>)stations.StationsAt(starIndex, ship.Time) : stations.StationsAt(starIndex);
            foreach (int st in at)
            {
                _forgotten.Remove(st);
                Learn(st);
                found++;
            }
            return found;
        }

        /// <summary>Remove a station from the list. It comes back only by targeting its star.</summary>
        public void Forget(int stationIndex)
        {
            if (_known.Remove(stationIndex)) _order.Remove(stationIndex);
            _forgotten.Add(stationIndex);
        }

        /// <summary>Learn every station within a range of the ship, in light-years, except the ones the player removed.</summary>
        public void Update(StationCatalogue stations, ShipState ship, double rangeLy)
        {
            stations.WithinRange(ship, rangeLy, _scratch);
            foreach (int i in _scratch) if (!_forgotten.Contains(i)) Learn(i);
        }

        private void Learn(int stationIndex)
        {
            if (_known.Add(stationIndex)) _order.Add(stationIndex);
        }
    }
}
