using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    /// <summary>
    /// Far from Sol a position held as one double steps in coarse jumps: about 20 m at 11 ly, 1 km at 1,000 ly and 70 km at
    /// 50,000 ly. The ship keeps what each step rounds away, so small movements are kept there as they are near Sol.
    /// Each test runs at all three distances.
    /// </summary>
    public class FloatingOriginTests
    {
        // A ship drifting along x at 1e-8 c for 1e5 steps of 1e-8 years: each step is about a metre, a tenth of a
        // double's step at this distance, so a plain sum would not move at all.
        private static ShipState Drifter(double Out)
        {
            var ship = new ShipState(new Vec3(Out, 0.0, 0.0), 0.0, new Vec3(1e-8, 0.0, 0.0));
            for (int i = 0; i < 100000; i++) ship.Coast(1e-8);
            return ship;
        }

        [TestCase(11.0)]
        [TestCase(1000.0)]
        [TestCase(50000.0)]
        public void SmallStepsFarFromSol_AreNotLost(double Out)
        {
            ShipState ship = Drifter(Out);
            Vec3 moved = -ship.VectorTo(new Vec3(Out, 0.0, 0.0));
            Assert.That(moved.X, Is.EqualTo(1e-11).Within(1e-13));
            Assert.That(moved.Y, Is.EqualTo(0.0).Within(1e-15));
        }

        [TestCase(11.0)]
        [TestCase(1000.0)]
        [TestCase(50000.0)]
        public void Clone_KeepsWhatWasRoundedAway(double Out)
        {
            ShipState ship = Drifter(Out);
            ShipState copy = ship.Clone();
            Vec3 a = ship.VectorTo(new Vec3(Out, 0.0, 0.0));
            Vec3 b = copy.VectorTo(new Vec3(Out, 0.0, 0.0));
            Assert.That(b.X, Is.EqualTo(a.X));
        }

        [TestCase(11.0)]
        [TestCase(1000.0)]
        [TestCase(50000.0)]
        public void DistanceToAStarJustAhead_ShrinksAsTheShipDrifts(double Out)
        {
            var star = new Star(1, new Vec3(Out + 1e-8, 0.0, 0.0), Vec3.Zero, 5f, 0.65f, false, false, "Near");
            double apart = star.Position.X - Out;   // exact: both are doubles close together
            ShipState ship = Drifter(Out);
            Assert.That(Targeting.Distance(ship, star), Is.EqualTo(apart - 1e-11).Within(1e-14));
        }

        [TestCase(11.0)]
        [TestCase(1000.0)]
        [TestCase(50000.0)]
        public void VectorTo_ForAMovingBody_AddsItsMotionAtTheEnd(double Out)
        {
            var ship = new ShipState(new Vec3(Out, 0.0, 0.0), 10.0);
            double point = Out + 1e-8;   // rounded to a double, as it is stored
            Vec3 v = ship.VectorTo(new Vec3(point, 0.0, 0.0), new Vec3(1e-4, 0.0, 0.0), 10.0);
            Assert.That(v.X, Is.EqualTo((point - Out) + 1e-3).Within(1e-14));
        }

        [TestCase(11.0)]
        [TestCase(1000.0)]
        [TestCase(50000.0)]
        public void ApparentView_OfAStationAHundredMetresAway_StillHasADirection(double Out)
        {
            // 100 metres to the side, at 11 ly out: the view must not give up this close.
            double hundredMetres = 100.0 / Units.MetersPerLightYear;
            var star = new Star(1, new Vec3(Out, hundredMetres, 0.0), Vec3.Zero, 5f, 0.65f, false, false, "Close");
            var ship = new ShipState(new Vec3(Out, 0.0, 0.0), 0.0);
            Vec3 dir; double doppler, dist;
            Assert.That(Optics.TryApparentView(ship, star, out dir, out doppler, out dist), Is.True);
            Assert.That(dist * Units.MetersPerLightYear, Is.EqualTo(100.0).Within(1.0));
        }
    }
}
