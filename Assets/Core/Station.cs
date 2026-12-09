using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// A trading station: a fixed offset from a host star, carried along with the star's own motion.
    /// (Orbits come later. For now a station simply sits at its offset.)
    /// </summary>
    public readonly struct Station
    {
        public readonly string Name;

        /// <summary>Index of the host star in the star catalogue.</summary>
        public readonly int HostIndex;

        /// <summary>Position relative to the host star, in light-years, in the galaxy frame's axes.</summary>
        public readonly Vec3 Offset;

        /// <summary>The galaxy time, in years from the start of the game, when the station was founded. Zero means it was there from the start.</summary>
        public readonly double FoundedYears;

        /// <summary>A shipyard is where upgrades will be sold. It still trades goods like any other station.</summary>
        public readonly bool Shipyard;

        public Station(string name, int hostIndex, Vec3 offset, double foundedYears = 0.0, bool shipyard = false)
        {
            Name = name;
            HostIndex = hostIndex;
            Offset = offset;
            FoundedYears = foundedYears;
            Shipyard = shipyard;
        }

        /// <summary>
        /// The station as a point that moves with its host star. It is built as a Star so the same optics and
        /// targeting code works on it. Its brightness is nominal, because stations are never drawn as stars.
        /// </summary>
        public Star Body(StarCatalogue stars)
        {
            Star host = stars[HostIndex];
            return new Star(host.HygId, host.Position + Offset, host.Velocity, 30f, 0.65f, false, false, Name);
        }
    }

    /// <summary>The stations in the game.</summary>
    public sealed class StationCatalogue
    {
        public const double AuInLightYears = 1.5812507409819728e-5;

        private readonly Station[] _stations;
        private readonly Star[] _bodies;

        // Positions and velocities in flat arrays, so that searching every station is a quick pass over memory.
        private readonly double[] _px, _py, _pz, _vx, _vy, _vz;
        private readonly Dictionary<int, List<int>> _byHost;

        public StationCatalogue(StarCatalogue stars, IList<Station> stations)
        {
            int n = stations.Count;
            _stations = new Station[n];
            _bodies = new Star[n];
            _px = new double[n]; _py = new double[n]; _pz = new double[n];
            _vx = new double[n]; _vy = new double[n]; _vz = new double[n];
            _byHost = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                _stations[i] = stations[i];
                _bodies[i] = stations[i].Body(stars);
                Vec3 p = _bodies[i].Position, v = _bodies[i].Velocity;
                _px[i] = p.X; _py[i] = p.Y; _pz[i] = p.Z;
                _vx[i] = v.X; _vy[i] = v.Y; _vz[i] = v.Z;
                List<int> list;
                if (!_byHost.TryGetValue(stations[i].HostIndex, out list)) { list = new List<int>(2); _byHost.Add(stations[i].HostIndex, list); }
                list.Add(i);
            }
        }

        public int Count { get { return _stations.Length; } }

        /// <summary>True once the station has been founded, at a galaxy time in years from the start of the game.</summary>
        public bool IsFounded(int index, double galaxyYears) { return galaxyYears >= _stations[index].FoundedYears; }

        public Station this[int index] { get { return _stations[index]; } }

        /// <summary>The station as a moving point, for optics and targeting.</summary>
        public Star Body(int index) { return _bodies[index]; }

        /// <summary>The indices of the stations at a star (none, one or two).</summary>
        public IList<int> StationsAt(int starIndex)
        {
            List<int> list;
            return _byHost.TryGetValue(starIndex, out list) ? (IList<int>)list : new int[0];
        }

        /// <summary>The stations at a star that have been founded by a galaxy time.</summary>
        public List<int> StationsAt(int starIndex, double galaxyYears)
        {
            var result = new List<int>(2);
            foreach (int i in StationsAt(starIndex)) if (IsFounded(i, galaxyYears)) result.Add(i);
            return result;
        }

        /// <summary>Distance in light-years from the ship to where a station is now, in the galaxy frame.</summary>
        public double Distance(int index, ShipState ship)
        {
            return Math.Sqrt(SqrDistance(index, ship.Position, ship.Time));
        }

        private double SqrDistance(int i, Vec3 shipPosition, double t)
        {
            double dx = _px[i] + _vx[i] * t - shipPosition.X;
            double dy = _py[i] + _vy[i] * t - shipPosition.Y;
            double dz = _pz[i] + _vz[i] * t - shipPosition.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>The nearest station to the ship, whatever the range. False if there are no stations.</summary>
        public bool Nearest(ShipState ship, out int index, out double distance)
        {
            index = -1;
            double best = double.MaxValue;
            Vec3 pos = ship.Position;
            double t = ship.Time;
            for (int i = 0; i < _stations.Length; i++)
            {
                if (t < _stations[i].FoundedYears) continue;
                double d2 = SqrDistance(i, pos, t);
                if (d2 < best) { best = d2; index = i; }
            }
            distance = index >= 0 ? Math.Sqrt(best) : double.MaxValue;
            return index >= 0;
        }

        /// <summary>Every station within a range of the ship, in light-years, in no particular order.</summary>
        public void WithinRange(ShipState ship, double range, List<int> result)
        {
            result.Clear();
            double r2 = range * range;
            Vec3 pos = ship.Position;
            double t = ship.Time;
            for (int i = 0; i < _stations.Length; i++)
                if (t >= _stations[i].FoundedYears && SqrDistance(i, pos, t) <= r2) result.Add(i);
        }

        /// <summary>The first two stations: Earth Station near Sol and an outpost at Proxima c.</summary>
        public static StationCatalogue CreateDefault(StarCatalogue stars)
        {
            return new StationCatalogue(stars, HandMade(stars));
        }

        /// <summary>
        /// The two hand-made stations, then every other star gets between none and two stations, made up from the star's
        /// index so that it is the same every time. About 40% of stars have none, 40% one and 20% two.
        /// </summary>
        public static StationCatalogue CreateWithProceduralStations(StarCatalogue stars, double settlementSpeedC = 0.1, double shipyardChance = 0.01)
        {
            List<Station> list = HandMade(stars);
            int proxima;
            if (!stars.TryFindByName("Proxima Centauri", out proxima)) proxima = -1;

            for (int s = 0; s < stars.Count; s++)
            {
                if (s == StarCatalogue.SolIndex || s == proxima) continue;
                double roll = Market.Unit(s, 100001);
                int count = roll < 0.4 ? 0 : (roll < 0.8 ? 1 : 2);
                for (int k = 0; k < count; k++)
                    list.Add(MakeStation(stars, s, k, list.Count, settlementSpeedC, shipyardChance));
            }
            return new StationCatalogue(stars, list);
        }

        private static List<Station> HandMade(StarCatalogue stars)
        {
            var list = new List<Station>();

            // Earth Station: 1 AU from the Sun, 20 degrees round from the ship's start point so there is a short first trip.
            double angle = 20.0 * Math.PI / 180.0;
            list.Add(new Station("Earth Station", StarCatalogue.SolIndex,
                new Vec3(Math.Cos(angle), Math.Sin(angle), 0.0) * AuInLightYears));

            // Proxima c: a candidate planet about 1.5 AU from Proxima Centauri.
            int proxima;
            if (stars.TryFindByName("Proxima Centauri", out proxima))
                list.Add(new Station("Proxima c Outpost", proxima, new Vec3(1.5 * AuInLightYears, 0.0, 0.0)));


            // The Jovian Shipyard: Jupiter's distance from the Sun, there from the start.
            list.Add(new Station("Jovian Shipyard", StarCatalogue.SolIndex,
                new Vec3(Math.Cos(2.1), Math.Sin(2.1), 0.0) * (5.2 * AuInLightYears), 0.0, true));

            return list;
        }

        private static readonly string[][] Suffixes =
        {
            /* Trade      */ new[] { "Station", "Trading Post", "Exchange", "Waypoint" },
            /* Farm       */ new[] { "Agri Ring", "Orchard Station", "Greenhouse", "Harvest Station" },
            /* Mining     */ new[] { "Mining Outpost", "Ore Depot", "Quarry Station", "Isotope Works" },
            /* Industrial */ new[] { "Works", "Foundry Station", "Assembly Yard", "Forge Station" },
        };

        // A station at a star: its place is about where a habitable planet would orbit, but never inside the star.
        private static Station MakeStation(StarCatalogue stars, int starIndex, int k, int stationIndex, double settlementSpeedC, double shipyardChance)
        {
            Star host = stars[starIndex];
            string hostName = host.Name != null ? host.Name : "HYG " + host.HygId;

            Market.Economy economy = Market.EconomyOf(stationIndex);
            string[] words = Suffixes[(int)economy];
            string suffix = words[(int)(Market.Unit(stationIndex, 2) * words.Length)];
            bool shipyard = Market.Unit(stationIndex, 7) < shipyardChance;
            string name = hostName + " " + (shipyard ? "Shipyard" : suffix) + (k > 0 ? " II" : "");

            // Settlement spreads out from Sol at a fraction of c, so a station at a star d light-years away is founded about
            // d / speed years in, give or take 30%. A second station at the same star comes up to a century later.
            Vec3 fromSol = host.Position - stars[StarCatalogue.SolIndex].Position;
            double founded = fromSol.Length / Math.Max(settlementSpeedC, 1e-6) * (0.7 + 0.6 * Market.Unit(stationIndex, 6));
            if (k > 0) founded += 100.0 * Market.Unit(stationIndex, 8);

            double luminosity = Math.Pow(10.0, -0.4 * (host.AbsoluteMagnitude - 4.83));
            double habitableAu = Math.Sqrt(Math.Max(luminosity, 1e-6));
            double radiusLy = Optics.StellarRadius(host.AbsoluteMagnitude, host.ColourIndex);
            double distanceLy = Math.Max(habitableAu * (0.5 + 1.5 * Market.Unit(stationIndex, 3)) * AuInLightYears, 4.0 * radiusLy);
            distanceLy = Math.Min(distanceLy, 40.0 * AuInLightYears);

            double az = 2.0 * Math.PI * Market.Unit(stationIndex, 4);
            double z = 2.0 * Market.Unit(stationIndex, 5) - 1.0;
            double r = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
            return new Station(name, starIndex, new Vec3(r * Math.Cos(az), r * Math.Sin(az), z) * distanceLy, founded, shipyard);
        }
    }
}
