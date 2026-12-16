using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class OpticsTests
    {
        [Test]
        public void ObservedFluxFactor_IsOneAtRest()
        {
            Assert.That(Optics.ObservedFluxFactor(1.0, 5772.0), Is.EqualTo(1.0).Within(1e-12));
        }

        [Test]
        public void ObservedFluxFactor_FollowsOneOverDInTheRayleighJeansLimit()
        {
            // A very hot star seen at 550 nm is deep in the Rayleigh-Jeans tail, where flux goes as 1 / D.
            Assert.That(Optics.ObservedFluxFactor(2.0, 1e7), Is.EqualTo(0.5).Within(1e-3));
            Assert.That(Optics.ObservedFluxFactor(0.5, 1e7), Is.EqualTo(2.0).Within(1e-2));
        }

        [Test]
        public void ObservedFluxFactor_FollowsTheWienFormulaForACoolStar()
        {
            // Cool star, so a = 26160 / 1500 is large and the Wien form exp(a - a/D) / D^2 holds.
            double a = 14387.77 / 0.55 / 1500.0;
            double expected = System.Math.Exp(a - a / 1.1) / (1.1 * 1.1);
            Assert.That(Optics.ObservedFluxFactor(1.1, 1500.0) / expected, Is.EqualTo(1.0).Within(1e-3));
        }

        [Test]
        public void ObservedFluxFactor_CoolStarsBrightenAheadAndFadeBehind()
        {
            Assert.That(Optics.ObservedFluxFactor(2.0, 3000.0), Is.GreaterThan(1.0));
            Assert.That(Optics.ObservedFluxFactor(0.3, 3000.0), Is.LessThan(1e-3));
        }

        [Test]
        public void ObservedFluxFactor_SurvivesExtremeShifts()
        {
            Assert.That(double.IsNaN(Optics.ObservedFluxFactor(1e-4, 3000.0)), Is.False);
            Assert.That(double.IsInfinity(Optics.ObservedFluxFactor(1e-4, 3000.0)), Is.False);
            Assert.That(double.IsNaN(Optics.ObservedFluxFactor(1e4, 3000.0)), Is.False);
        }

        private static Star StaticStar(double x, double y, double z)
        {
            return new Star(1, new Vec3(x, y, z), Vec3.Zero, 0f, 0.65f, false, false, null);
        }

        [Test]
        public void AtRest_StarIsWhereItIsAndUnshifted()
        {
            var ship = new ShipState();
            Vec3 dir; double doppler, dist;

            Assert.That(Optics.TryApparentView(ship, StaticStar(5, 0, 0), out dir, out doppler, out dist), Is.True);
            Assert.That(dir.X, Is.EqualTo(1.0).Within(1e-12));
            Assert.That(dir.Y, Is.EqualTo(0.0).Within(1e-12));
            Assert.That(doppler, Is.EqualTo(1.0).Within(1e-12));
            Assert.That(dist, Is.EqualTo(5.0).Within(1e-12));
        }

        [Test]
        public void HeadOn_AtPointSixC_IsBlueshiftedByTwo()
        {
            // Doppler factor for head-on approach is gamma * (1 + beta) = 1.25 * 1.6 = 2.
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.6, 0, 0));
            Vec3 dir; double doppler, dist;

            Assert.That(Optics.TryApparentView(ship, StaticStar(100, 0, 0), out dir, out doppler, out dist), Is.True);
            Assert.That(dir.X, Is.EqualTo(1.0).Within(1e-12));
            Assert.That(doppler, Is.EqualTo(2.0).Within(1e-12));
        }

        [Test]
        public void SidewaysStar_IsPulledTowardTheDirectionOfTravel()
        {
            // A star at right angles in the galaxy frame appears at cos(theta') = beta = 0.6 from the heading.
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.6, 0, 0));
            Vec3 dir; double doppler, dist;

            Assert.That(Optics.TryApparentView(ship, StaticStar(0, 100, 0), out dir, out doppler, out dist), Is.True);
            Assert.That(dir.X, Is.EqualTo(0.6).Within(1e-12));
            Assert.That(dir.Y, Is.EqualTo(0.8).Within(1e-12));
            Assert.That(dir.Z, Is.EqualTo(0.0).Within(1e-12));
            Assert.That(doppler, Is.EqualTo(1.25).Within(1e-12));   // transverse: gamma
        }

        [Test]
        public void WarmStart_GivesTheSameViewAsSolvingFromScratch()
        {
            var ship = new ShipState(new Vec3(1.0, 2.0, 3.0), 50.0);
            var star = new Star(1, new Vec3(10, -4, 7), new Vec3(1e-4, -2e-5, 3e-5), 0f, 0.65f, false, false, null);

            Vec3 dirA; double dopplerA, distA;
            Assert.That(Optics.TryApparentView(ship, star, out dirA, out dopplerA, out distA), Is.True);

            // Warm up on the ship a little earlier, as the last frame would have, then solve for the ship now.
            var before = new ShipState(new Vec3(0.9, 2.0, 3.0), 49.9);
            double emission = double.NaN;
            Vec3 d0; double dop0, dist0;
            Optics.TryApparentView(before, star, ref emission, out d0, out dop0, out dist0);
            Assert.That(double.IsNaN(emission), Is.False);

            Vec3 dirB; double dopplerB, distB;
            Assert.That(Optics.TryApparentView(ship, star, ref emission, out dirB, out dopplerB, out distB), Is.True);
            Assert.That(distB, Is.EqualTo(distA).Within(1e-10));
            Assert.That(dopplerB, Is.EqualTo(dopplerA).Within(1e-10));
            Assert.That(dirB.X, Is.EqualTo(dirA.X).Within(1e-10));
            Assert.That(dirB.Y, Is.EqualTo(dirA.Y).Within(1e-10));
            Assert.That(dirB.Z, Is.EqualTo(dirA.Z).Within(1e-10));
            Assert.That(emission, Is.EqualTo(ship.Time - distB).Within(1e-10));
        }

        [Test]
        public void WarmStart_IgnoresAStaleGuessFromTheFuture()
        {
            // After a reset the ship's time is earlier than the saved emission time. The guess must not be used.
            var ship = new ShipState(new Vec3(0, 0, 0), 1.0);
            var star = StaticStar(5, 0, 0);
            double emission = 100.0;
            Vec3 dir; double doppler, dist;
            Assert.That(Optics.TryApparentView(ship, star, ref emission, out dir, out doppler, out dist), Is.True);
            Assert.That(dist, Is.EqualTo(5.0).Within(1e-12));
            Assert.That(emission, Is.EqualTo(1.0 - 5.0).Within(1e-10));
        }

        [Test]
        public void MovingStar_IsSeenWhereItWasWhenTheLightLeft()
        {
            // Star starts 10 ly away and recedes at 0.1c. Light arriving now left it at t = -10/1.1,
            // when it was 10/1.1 ly away.
            var ship = new ShipState();
            var star = new Star(1, new Vec3(10, 0, 0), new Vec3(0.1, 0, 0), 0f, 0.65f, false, false, null);
            Vec3 dir; double doppler, dist;

            Assert.That(Optics.TryApparentView(ship, star, out dir, out doppler, out dist), Is.True);
            Assert.That(dist, Is.EqualTo(10.0 / 1.1).Within(1e-9));
        }

        [Test]
        public void StarAtTheShipPosition_GivesNoView()
        {
            var ship = new ShipState();
            Vec3 dir; double doppler, dist;
            Assert.That(Optics.TryApparentView(ship, StaticStar(0, 0, 0), out dir, out doppler, out dist), Is.False);
        }

        [Test]
        public void VeryCloseStar_StillGivesAView()
        {
            var ship = new ShipState();
            Vec3 dir; double doppler, dist;
            Assert.That(Optics.TryApparentView(ship, StaticStar(1e-9, 0, 0), out dir, out doppler, out dist), Is.True);
            Assert.That(dir.X, Is.EqualTo(1.0).Within(1e-9));
            Assert.That(dist, Is.EqualTo(1e-9).Within(1e-15));
        }

        [Test]
        public void StellarRadius_OfTheSun_IsAboutOneSolarRadius()
        {
            double r = Optics.StellarRadius(4.85, 0.656);   // Sol's values in the catalogue
            Assert.That(r, Is.EqualTo(Optics.SolarRadiusLy).Within(0.05 * Optics.SolarRadiusLy));
        }

        [Test]
        public void StellarRadius_GrowsWithBrightnessAtTheSameColour()
        {
            Assert.That(Optics.StellarRadius(0.0, 0.65), Is.GreaterThan(Optics.StellarRadius(5.0, 0.65)));
        }

        [Test]
        public void StandoffFromSurface_IsTheRadiusPlusTheClearance()
        {
            double clearance = 1.0 * Units.AuInLightYears;
            double giant = Optics.StandoffFromSurface(-6.0, 1.85, clearance);   // a red supergiant
            Assert.That(giant, Is.EqualTo(Optics.StellarRadius(-6.0, 1.85) + clearance).Within(1e-15));
            Assert.That(giant, Is.GreaterThan(clearance));
        }

        [Test]
        public void StandoffFromSurface_ForAGiantIsOutsideTheStar()
        {
            double clearance = 1.0 * Units.AuInLightYears;
            double radius = Optics.StellarRadius(-6.0, 1.85);
            Assert.That(radius, Is.GreaterThan(clearance), "the case this guards against: 1 AU from the centre is inside the star");
            Assert.That(Optics.StandoffFromSurface(-6.0, 1.85, clearance) - radius, Is.EqualTo(clearance).Within(1e-15));
        }

        [Test]
        public void StandoffFromSurface_ForTheSunBarelyDiffersFromTheClearance()
        {
            double clearance = 1.0 * Units.AuInLightYears;
            double standoff = Optics.StandoffFromSurface(4.85, 0.656, clearance);
            Assert.That(standoff, Is.EqualTo(clearance).Within(0.01 * clearance));   // the Sun is about 0.5 percent of an AU
        }

        [Test]
        public void StellarRadius_NeverFallsBelowTheFloor()
        {
            double r = Optics.StellarRadius(15.6, 1.9);     // a very dim red dwarf
            Assert.That(r, Is.EqualTo(Optics.MinStellarRadiusSolar * Optics.SolarRadiusLy).Within(1e-12));
        }
    }
}
