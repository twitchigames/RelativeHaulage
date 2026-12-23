using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>The numbers behind the faction map. All of them are placeholders to tune.</summary>
    public sealed class FactionSettings
    {
        /// <summary>How many factions there are by the end of the horizon (some may have died by then).</summary>
        public int FactionCount = 24;
        /// <summary>Years of galaxy time over which the later factions are born.</summary>
        public double HorizonYears = 1500.0;
        /// <summary>How far from Sol the two rival starting factions begin, in light-years.</summary>
        public double RivalStartLy = 12.0;
        /// <summary>The speed of the settlement wave, as a fraction of c. Daughters appear within its reach.</summary>
        public double SettlementSpeedC = 0.1;
        /// <summary>How far from its parent's seed a daughter appears, as a fraction of the settlement radius at that time.</summary>
        public double SplitDistanceFraction = 0.5;
        /// <summary>The least distance a daughter appears from its parent, in light-years.</summary>
        public double MinSplitLy = 5.0;
        /// <summary>A faction's strength grows by this fraction of its starting strength each year, before per-faction variation.</summary>
        public double BaseGrowthPerYear = 1.0 / 300.0;
        /// <summary>A daughter starts with this fraction of its parent's strength.</summary>
        public double SplitShare = 0.3;
        /// <summary>The Sol faction's strength is multiplied by this, to tilt the balance in its favour.</summary>
        public double SolTilt = 1.15;
        /// <summary>The chance that a faction dies out some time after it is born.</summary>
        public double DeathChance = 0.25;
        /// <summary>The shortest life of a faction that dies, in years.</summary>
        public double MinLifetimeYears = 300.0;
        /// <summary>The spread added to the shortest life, in years.</summary>
        public double LifetimeSpreadYears = 900.0;
        /// <summary>How long a dying faction takes to fade away, in years.</summary>
        public double FadeYears = 60.0;
        /// <summary>A place is contested (a war zone) when the leader's pull beats the runner-up's by less than this fraction.</summary>
        public double ContestedMargin = 0.12;
        /// <summary>Added to every distance so a place right on a seed does not get an infinite pull, in light-years.</summary>
        public double SofteningLy = 1.0;
    }

    /// <summary>One faction: a seed point that gains and loses strength over time.</summary>
    public sealed class Faction
    {
        public string Name;
        /// <summary>
        /// The name of the star the faction spawns from, for the factions that start at a named star (Sol, Procyon), or empty.
        /// It names the faction's folder of station models.
        /// </summary>
        public string HomeStar = "";
        public Vec3 Position;
        public double BirthYears;
        /// <summary>The faction this one split from, or -1 for the ones that were there from the start.</summary>
        public int Parent;
        public double StartStrength;
        public double GrowthPerYear;
        /// <summary>When the faction dies, or infinity if it never does.</summary>
        public double DeathYears;
    }

    /// <summary>
    /// Who owns which part of the galaxy, and when. A handful of seed points, each with a strength that changes over time.
    /// A place belongs to the faction with the strongest pull on it, which is strength divided by distance. Nothing is
    /// simulated: the same seed and date always give the same answer. Plain C# with no Unity code.
    /// </summary>
    public sealed class FactionMap
    {
        public FactionSettings Settings { get; private set; }
        private readonly List<Faction> _factions = new List<Faction>();
        private readonly uint _mix;
        private readonly Vec3? _secondPosition;
        private readonly string _secondHomeStar;

        public int Count { get { return _factions.Count; } }
        public Faction this[int index] { get { return _factions[index]; } }

        /// <summary>
        /// secondPosition and secondHomeStar, when given, put the second starting faction at a named star. Without them it
        /// starts a seeded distance and direction from Sol, as the third one always does.
        /// </summary>
        public FactionMap(int worldSeed, Vec3 solPosition, FactionSettings settings = null, Vec3? secondPosition = null, string secondHomeStar = null)
        {
            _secondPosition = secondPosition;
            _secondHomeStar = secondHomeStar ?? "";
            Settings = settings ?? new FactionSettings();
            _mix = Market.Hash((uint)worldSeed ^ 0xFAC710E5u);
            Generate(solPosition);
        }

        private double U(int k, int salt)
        {
            return Market.Hash((uint)(k * 2654435761u) ^ Market.Hash((uint)salt + 0x9E3779B9u) ^ _mix) / 4294967296.0;
        }

        private Vec3 Direction(int k, int salt)
        {
            double z = 2.0 * U(k, salt) - 1.0;
            double phi = 2.0 * Math.PI * U(k, salt + 1);
            double r = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
            return new Vec3(r * Math.Cos(phi), r * Math.Sin(phi), z);
        }

        private void Generate(Vec3 sol)
        {
            FactionSettings s = Settings;
            int n = Math.Max(3, s.FactionCount);

            for (int k = 0; k < n; k++)
            {
                var f = new Faction();
                f.Name = k == 0 ? "Federation Earth" : "Faction " + (k + 1);
                f.GrowthPerYear = s.BaseGrowthPerYear * (0.7 + 0.6 * U(k, 10));
                f.DeathYears = double.PositiveInfinity;

                if (k < 3)
                {
                    f.Parent = -1;
                    f.BirthYears = 0.0;
                    f.StartStrength = 1.0;
                    f.Position = k == 0 ? sol : sol + Direction(k, 20) * (s.RivalStartLy * (0.8 + 0.4 * U(k, 22)));
                    if (k == 0) f.HomeStar = "Sol";
                    if (k == 1 && _secondPosition.HasValue) { f.Position = _secondPosition.Value; f.HomeStar = _secondHomeStar; }
                }
                else
                {
                    double birth = s.HorizonYears * ((k - 2.5) / (n - 2.5)) * (0.8 + 0.4 * U(k, 30));
                    birth = Math.Min(birth, s.HorizonYears);
                    f.BirthYears = birth;

                    // The parent is one of the factions already alive at that time.
                    var alive = new List<int>();
                    for (int j = 0; j < _factions.Count; j++)
                        if (StrengthOf(_factions[j], j, birth) > 0.0) alive.Add(j);
                    int parent = alive.Count > 0 ? alive[(int)(U(k, 32) * alive.Count) % alive.Count] : 0;
                    f.Parent = parent;

                    double reach = s.SettlementSpeedC * birth;
                    double away = Math.Max(s.MinSplitLy, s.SplitDistanceFraction * reach);
                    f.Position = _factions[parent].Position + Direction(k, 34) * away;
                    f.StartStrength = s.SplitShare * Math.Max(StrengthOf(_factions[parent], parent, birth), 0.2);
                }

                if (U(k, 40) < s.DeathChance)
                    f.DeathYears = f.BirthYears + s.MinLifetimeYears + s.LifetimeSpreadYears * U(k, 42);

                _factions.Add(f);
            }
        }

        private double StrengthOf(Faction f, int index, double t)
        {
            if (t < f.BirthYears || t >= f.DeathYears) return 0.0;
            double s = f.StartStrength * (1.0 + f.GrowthPerYear * (t - f.BirthYears));
            if (!double.IsPositiveInfinity(f.DeathYears) && t > f.DeathYears - Settings.FadeYears)
                s *= (f.DeathYears - t) / Settings.FadeYears;
            if (index == 0) s *= Settings.SolTilt;
            return s;
        }

        /// <summary>A faction's strength at a time. Zero before it is born and after it dies.</summary>
        public double Strength(int faction, double years) { return StrengthOf(_factions[faction], faction, years); }

        public bool IsAlive(int faction, double years) { return Strength(faction, years) > 0.0; }

        public int AliveCount(double years)
        {
            int n = 0;
            for (int i = 0; i < _factions.Count; i++) if (IsAlive(i, years)) n++;
            return n;
        }

        /// <summary>How hard a faction pulls on a place at a time.</summary>
        public double Pull(int faction, Vec3 position, double years)
        {
            double st = Strength(faction, years);
            if (st <= 0.0) return 0.0;
            return st / ((position - _factions[faction].Position).Length + Settings.SofteningLy);
        }

        /// <summary>
        /// The faction that owns a place at a time, or -1 if none is alive. margin is how far ahead of the runner-up it is, as
        /// a fraction of its own pull: 1 when nothing else pulls at all, near 0 for a tie.
        /// </summary>
        public int Owner(Vec3 position, double years, out double margin)
        {
            int best = -1;
            double bestPull = 0.0, second = 0.0;
            for (int i = 0; i < _factions.Count; i++)
            {
                double p = Pull(i, position, years);
                if (p > bestPull) { second = bestPull; bestPull = p; best = i; }
                else if (p > second) second = p;
            }
            margin = best < 0 ? 0.0 : (bestPull - second) / bestPull;
            return best;
        }

        public int Owner(Vec3 position, double years)
        {
            double m;
            return Owner(position, years, out m);
        }

        /// <summary>True when a place is too close to call between its two strongest factions.</summary>
        public bool IsContested(Vec3 position, double years)
        {
            double m;
            int o = Owner(position, years, out m);
            return o >= 0 && m < Settings.ContestedMargin;
        }
    }

    /// <summary>
    /// Who owns each station. The seeded map gives the answer, and a log of the stations the player has pushed toward a faction
    /// overrides it from the moment of the push. A station's founder is who owned its place when it was founded.
    /// </summary>
    public sealed class StationOwnership
    {
        private struct Push { public int Station; public int Faction; public double Years; }

        private readonly FactionMap _map;
        private readonly StarCatalogue _stars;
        private readonly StationCatalogue _stations;
        private readonly List<Push> _log = new List<Push>();

        public FactionMap Map { get { return _map; } }

        public StationOwnership(FactionMap map, StarCatalogue stars, StationCatalogue stations)
        {
            _map = map;
            _stars = stars;
            _stations = stations;
        }

        private Vec3 PositionAt(int station, double years)
        {
            return _stations.Body(station).PositionAt(years);
        }

        /// <summary>Record that the player pushed a station to a faction at a time.</summary>
        public void Influence(int station, int faction, double years)
        {
            _log.Add(new Push { Station = station, Faction = faction, Years = years });
        }

        /// <summary>Who owns a station at a galaxy time. margin is 1 for a station the player has pushed.</summary>
        public int OwnerOf(int station, double years, out double margin)
        {
            int best = -1; double bestTime = double.NegativeInfinity;
            for (int i = 0; i < _log.Count; i++)
            {
                Push p = _log[i];
                if (p.Station == station && p.Years <= years && p.Years >= bestTime) { best = p.Faction; bestTime = p.Years; }
            }
            if (best >= 0) { margin = 1.0; return best; }
            return _map.Owner(PositionAt(station, years), years, out margin);
        }

        public int OwnerOf(int station, double years)
        {
            double m;
            return OwnerOf(station, years, out m);
        }

        /// <summary>True when a station is on a contested border at a time.</summary>
        public bool IsWarZone(int station, double years)
        {
            double m;
            int o = OwnerOf(station, years, out m);
            return o >= 0 && m < _map.Settings.ContestedMargin;
        }

        /// <summary>The faction that founded a station: the owner of its place on the day it was founded, whatever happened since.</summary>
        public int FoundingFaction(int station)
        {
            double t = _stations[station].FoundedYears;
            return _map.Owner(PositionAt(station, t), t);
        }
    }

    /// <summary>
    /// How the player stands with each faction, as a percentage from 0% to 150%:
    ///   0% to 10%   attack on sight (10% and below)
    ///   50%         neutral, where every faction starts
    ///   150%        the most there is, for those the faction would (symbolically) die for
    /// Standing has a small effect on prices: above neutral, buying is a little cheaper and selling a little better, and
    /// below neutral the other way round. The effect grows in a straight line from neutral to each end of the scale.
    /// </summary>
    public sealed class FactionRelations
    {
        /// <summary>The lowest standing there is, in per cent.</summary>
        public const double Min = 0.0;
        /// <summary>The highest standing there is, in per cent.</summary>
        public const double Max = 150.0;
        /// <summary>Neutral standing, in per cent. Every faction starts here.</summary>
        public const double Neutral = 50.0;
        /// <summary>At or below this standing, in per cent, the faction attacks on sight.</summary>
        public const double HostileAt = 10.0;

        private readonly Dictionary<int, double> _value = new Dictionary<int, double>();

        /// <summary>The most prices can move, at either end of the scale, as a fraction (0.03 is three per cent).</summary>
        public double MaxPriceEffect;

        public FactionRelations(double maxPriceEffect = 0.03)
        {
            MaxPriceEffect = maxPriceEffect;
        }

        /// <summary>A standing kept inside the scale.</summary>
        public static double Clamp(double standing)
        {
            return Math.Max(Min, Math.Min(Max, standing));
        }

        /// <summary>The standing with a faction, in per cent. Neutral until something changes it.</summary>
        public double Get(int faction)
        {
            double v;
            return _value.TryGetValue(faction, out v) ? v : Neutral;
        }

        /// <summary>Moves the standing with a faction by some percentage points, kept inside the scale.</summary>
        public void Add(int faction, double points)
        {
            _value[faction] = Clamp(Get(faction) + points);
        }

        /// <summary>Whether a faction at this standing attacks the player on sight.</summary>
        public static bool IsHostile(double standing)
        {
            return Clamp(standing) <= HostileAt;
        }

        /// <summary>
        /// The price effect for a standing, from -MaxPriceEffect at 0% through zero at neutral to +MaxPriceEffect at 150%.
        /// </summary>
        public double PriceEffect(double standing)
        {
            double s = Clamp(standing);
            if (s >= Neutral) return MaxPriceEffect * (s - Neutral) / (Max - Neutral);
            return -MaxPriceEffect * (Neutral - s) / (Neutral - Min);
        }

        /// <summary>What the player pays, as a multiple of the normal price, at a standing.</summary>
        public double BuyFactor(double standing) { return 1.0 - PriceEffect(standing); }

        /// <summary>What the player is paid, as a multiple of the normal price, at a standing.</summary>
        public double SellFactor(double standing) { return 1.0 + PriceEffect(standing); }
    }
}
