using System;

namespace RelativisticTrader.Core
{
    /// <summary>What the ship's power is doing right now.</summary>
    public enum PowerState
    {
        /// <summary>Output covers the load.</summary>
        Normal,
        /// <summary>The load is above the reactor's output and the emergency capacitor is covering the gap. Alarm.</summary>
        CapacitorDraw,
        /// <summary>The load is above output and the capacitor cannot cover it (empty, or the gap is beyond its rating).</summary>
        SafeMode,
        /// <summary>Output has fallen below what life support needs. The run is over.</summary>
        Dead
    }

    /// <summary>The numbers behind the power system. All power is in watts, energy in joules, time in years of ship time.</summary>
    public sealed class PowerSettings
    {
        /// <summary>Reactor output when new.</summary>
        public double ReactorWatts = 1e9;
        /// <summary>Half-life of the reactor's fuel in years. Default is americium-241.</summary>
        public double HalfLifeYears = 432.2;
        /// <summary>Power life support needs. When output falls below this the player dies.</summary>
        public double LifeSupportWatts = 2e8;
        /// <summary>Power all the other ship systems draw together.</summary>
        public double SystemsWatts = 5e7;
        /// <summary>The most power the capacitor can deliver at once.</summary>
        public double CapacitorRatingWatts = 3e9;
        /// <summary>How long the capacitor could carry a draw at its full rating. Its energy is rating times this.</summary>
        public double CapacitorSecondsAtRating = 86400.0;
        /// <summary>Area of the shield's front face in square metres.</summary>
        public double ShieldAreaSquareMetres = 10.0;
        /// <summary>The fraction of the impact power the shield draws from the ship. A placeholder to tune.</summary>
        public double ShieldDrawFraction = 0.002;
        /// <summary>What the reaction drives draw at full push, in watts. They draw only while firing, in proportion to the push. A placeholder to tune.</summary>
        public double ReactionDriveWatts = 2e8;
        /// <summary>Gas density of interstellar space in hydrogen atoms per cubic centimetre.</summary>
        public double AtomsPerCm3 = 1.0;
    }

    /// <summary>
    /// The ship's power: a decaying reactor, a set of loads (life support, systems, the shield) and an emergency capacitor that
    /// covers an overdraw. Plain C# with no Unity code. The reactor decays on the ship's clock.
    /// </summary>
    public sealed class PowerSystem
    {
        private const double C = Units.MetersPerSecondPerC, ProtonJoules = 1.5032e-10;

        public PowerSettings Settings { get; private set; }

        /// <summary>Years of ship time since the reactor was new.</summary>
        public double AgeYears { get; private set; }
        /// <summary>Energy in the capacitor, in joules.</summary>
        public double StoredJoules { get; private set; }
        public PowerState State { get; private set; }
        /// <summary>Reactor output now, in watts.</summary>
        public double OutputWatts { get; private set; }
        /// <summary>Total load now, in watts.</summary>
        public double LoadWatts { get; private set; }
        /// <summary>The shield's share of the load, in watts.</summary>
        public double ShieldWatts { get; private set; }
        /// <summary>The reaction drives' share of the load, in watts. Zero when they are not firing.</summary>
        public double ReactionWatts { get; private set; }

        public PowerSystem(PowerSettings settings = null)
        {
            Settings = settings ?? new PowerSettings();
            AgeYears = 0.0;
            StoredJoules = CapacityJoules;
            State = PowerState.Normal;
            OutputWatts = OutputAt(0.0);
            LoadWatts = Settings.LifeSupportWatts + Settings.SystemsWatts;
        }

        /// <summary>The energy the capacitor holds when full.</summary>
        public double CapacityJoules { get { return Settings.CapacitorRatingWatts * Settings.CapacitorSecondsAtRating; } }

        /// <summary>How full the capacitor is, 0 to 1.</summary>
        public double CapacitorFraction { get { return CapacityJoules <= 0.0 ? 0.0 : StoredJoules / CapacityJoules; } }

        /// <summary>The reactor's output when it is the given age.</summary>
        public double OutputAt(double ageYears)
        {
            return Settings.ReactorWatts * Math.Pow(0.5, ageYears / Settings.HalfLifeYears);
        }

        /// <summary>Years of ship time, from now, until the output falls below life support's need. Zero if it already has.</summary>
        public double YearsUntilDeath
        {
            get
            {
                if (Settings.LifeSupportWatts <= 0.0) return double.PositiveInfinity;
                double ageAtDeath = Settings.HalfLifeYears * Math.Log(Settings.ReactorWatts / Settings.LifeSupportWatts, 2.0);
                return Math.Max(0.0, ageAtDeath - AgeYears);
            }
        }

        /// <summary>Power arriving on each square metre of the shield's front, in watts: the atoms swept up per second in the
        /// ship's frame times the kinetic energy each carries, (gamma - 1) times the proton rest energy.</summary>
        public static double ImpactPowerPerSquareMetre(double gamma, double atomsPerCm3)
        {
            if (gamma <= 1.0) return 0.0;
            double beta = Math.Sqrt(1.0 - 1.0 / (gamma * gamma));
            double n = atomsPerCm3 * 1e6;
            return n * gamma * beta * C * (gamma - 1.0) * ProtonJoules;
        }

        /// <summary>What the shield draws from the ship at this gamma, in watts.</summary>
        public double ShieldDrawAt(double gamma)
        {
            return Settings.ShieldDrawFraction * Settings.ShieldAreaSquareMetres * ImpactPowerPerSquareMetre(gamma, Settings.AtomsPerCm3);
        }

        /// <summary>The highest gamma the reactor alone can hold up right now, with the other loads running. Never above the
        /// ceiling. One if there is no spare power at all.</summary>
        public double SustainableGamma(double ceiling)
        {
            double spare = OutputWatts - Settings.LifeSupportWatts - Settings.SystemsWatts;
            if (spare <= 0.0) return 1.0;
            if (ShieldDrawAt(ceiling) <= spare) return ceiling;
            double lo = 1.0, hi = ceiling;
            for (int i = 0; i < 200; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (ShieldDrawAt(mid) <= spare) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>
        /// Advance by dTauYears of ship time at the given gamma. reactionLevel is how hard the reaction drives are firing over the
        /// step, 0 to 1, and they draw that fraction of their full power.
        /// </summary>
        public void Step(double dTauYears, double gamma, double reactionLevel = 0.0)
        {
            if (State == PowerState.Dead) return;

            // The reactor decays during the step, so use its output halfway through.
            double mid = OutputAt(AgeYears + 0.5 * dTauYears);
            AgeYears += dTauYears;
            OutputWatts = OutputAt(AgeYears);
            ShieldWatts = ShieldDrawAt(gamma);
            ReactionWatts = Settings.ReactionDriveWatts * Math.Max(0.0, Math.Min(1.0, reactionLevel));
            LoadWatts = Settings.LifeSupportWatts + Settings.SystemsWatts + ShieldWatts + ReactionWatts;

            if (OutputWatts < Settings.LifeSupportWatts)
            {
                State = PowerState.Dead;
                return;
            }

            double seconds = dTauYears * Units.SecondsPerYear;
            double balance = mid - LoadWatts;   // watts: positive is spare, negative is an overdraw
            if (balance >= 0.0)
            {
                double charge = Math.Min(balance, Settings.CapacitorRatingWatts) * seconds;
                StoredJoules = Math.Min(CapacityJoules, StoredJoules + charge);
                State = PowerState.Normal;
                return;
            }

            double wanted = -balance * seconds;
            double deliverable = Math.Min(StoredJoules, Settings.CapacitorRatingWatts * seconds);
            if (deliverable >= wanted)
            {
                StoredJoules -= wanted;
                State = PowerState.CapacitorDraw;
            }
            else
            {
                StoredJoules -= deliverable;
                State = PowerState.SafeMode;
            }
        }
    }
}
