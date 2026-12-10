using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class PowerSystemTests
    {
        [Test]
        public void Reactor_HalvesEveryHalfLife()
        {
            var p = new PowerSystem();
            double half = p.Settings.HalfLifeYears;
            Assert.That(p.OutputAt(half), Is.EqualTo(0.5 * p.Settings.ReactorWatts).Within(1e-3));
            Assert.That(p.OutputAt(2.0 * half), Is.EqualTo(0.25 * p.Settings.ReactorWatts).Within(1e-3));
        }

        [Test]
        public void StartingRun_IsAboutAThousandYears()
        {
            var p = new PowerSystem();
            Assert.That(p.YearsUntilDeath, Is.InRange(950.0, 1050.0));
        }

        [Test]
        public void AtRest_PowerIsNotAConcern()
        {
            var p = new PowerSystem();
            p.Step(1.0, 1.0);
            Assert.That(p.State, Is.EqualTo(PowerState.Normal));
            Assert.That(p.CapacitorFraction, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void ShieldDraw_GrowsAsGammaSquared()
        {
            var p = new PowerSystem();
            double a = p.ShieldDrawAt(100.0), b = p.ShieldDrawAt(1000.0);
            Assert.That(b / a, Is.EqualTo(100.0).Within(2.0));
            Assert.That(p.ShieldDrawAt(1.0), Is.EqualTo(0.0));
        }

        [Test]
        public void SustainableGamma_MatchesTheSpareOutput()
        {
            var p = new PowerSystem();
            double g = p.SustainableGamma(1e6);
            double spare = p.OutputWatts - p.Settings.LifeSupportWatts - p.Settings.SystemsWatts;
            Assert.That(p.ShieldDrawAt(g), Is.EqualTo(spare).Within(spare * 1e-6));
            Assert.That(g, Is.GreaterThan(100.0));   // modest speeds are fine to start with
        }

        [Test]
        public void SustainableGamma_FallsAsTheReactorDecays()
        {
            var p = new PowerSystem();
            double before = p.SustainableGamma(1e6);
            p.Step(p.Settings.HalfLifeYears, 1.0);
            Assert.That(p.SustainableGamma(1e6), Is.LessThan(before));
        }

        [Test]
        public void SustainableGamma_IsOneWithNoSpare()
        {
            var s = new PowerSettings { SystemsWatts = 9e8 };   // 0.9 GW systems + 0.2 GW life support > 1 GW
            var p = new PowerSystem(s);
            Assert.That(p.SustainableGamma(1e6), Is.EqualTo(1.0));
        }

        [Test]
        public void Overdraw_IsCoveredByTheCapacitorWithAnAlarm()
        {
            var p = new PowerSystem();
            double g = p.SustainableGamma(1e6) * 1.5;
            double dt = 3600.0 / Units.SecondsPerYear;   // an hour
            p.Step(dt, g);
            Assert.That(p.State, Is.EqualTo(PowerState.CapacitorDraw));
            Assert.That(p.CapacitorFraction, Is.LessThan(1.0));
        }

        [Test]
        public void Overdraw_EmptiesTheCapacitorThenGoesToSafeMode()
        {
            var p = new PowerSystem();
            double g = p.SustainableGamma(1e6) * 1.8;
            double day = 86400.0 / Units.SecondsPerYear;
            PowerState last = PowerState.Normal;
            for (int i = 0; i < 400; i++) { p.Step(day, g); last = p.State; if (last == PowerState.SafeMode) break; }
            Assert.That(last, Is.EqualTo(PowerState.SafeMode));
            Assert.That(p.StoredJoules, Is.EqualTo(0.0).Within(1e-3));
        }

        [Test]
        public void Overdraw_BeyondTheRatingGoesStraightToSafeMode()
        {
            var p = new PowerSystem();
            p.Step(3600.0 / Units.SecondsPerYear, 1e5);   // a draw far above the capacitor's rating
            Assert.That(p.State, Is.EqualTo(PowerState.SafeMode));
        }

        [Test]
        public void Surplus_RechargesTheCapacitor()
        {
            var p = new PowerSystem();
            double g = p.SustainableGamma(1e6) * 1.5;
            p.Step(3600.0 / Units.SecondsPerYear, g);
            double drained = p.StoredJoules;
            p.Step(1.0 / 365.25, 1.0);   // a day at rest
            Assert.That(p.StoredJoules, Is.GreaterThan(drained));
        }

        [Test]
        public void Death_WhenOutputFallsBelowLifeSupport()
        {
            var p = new PowerSystem();
            p.Step(p.YearsUntilDeath + 1.0, 1.0);
            Assert.That(p.State, Is.EqualTo(PowerState.Dead));
            double age = p.AgeYears;
            p.Step(10.0, 1.0);
            Assert.That(p.AgeYears, Is.EqualTo(age));   // nothing moves once dead
        }
    }
}
