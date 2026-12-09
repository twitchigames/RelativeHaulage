using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class StarClockTests
    {
        private static Star StarAt(Vec3 p, Vec3 v) { return new Star(1, p, v, 0f, 0.65f, false, false, null); }

        [Test]
        public void AStarAtRest_ReadsGalaxyTime()
        {
            Assert.That(StarClock.Reading(StarAt(new Vec3(4, 0, 0), Vec3.Zero), 7.0, new Vec3(1, 2, 3)), Is.EqualTo(7.0).Within(1e-12));
        }

        [Test]
        public void AtItsOwnPosition_AMovingStarRunsSlowByGamma()
        {
            var star = StarAt(Vec3.Zero, new Vec3(0.6, 0, 0));
            Assert.That(StarClock.Reading(star, 10.0, star.PositionAt(10.0)), Is.EqualTo(8.0).Within(1e-9));
        }

        [Test]
        public void SeparationShiftsTheReadingBySimultaneity()
        {
            // A star moving at 1e-4 c along x, and an event 4 ly ahead of it along x: the clock is behind by v x gamma.
            var star = StarAt(Vec3.Zero, new Vec3(1e-4, 0, 0));
            double r = StarClock.Reading(star, 0.0, new Vec3(4, 0, 0));
            Assert.That(r, Is.EqualTo(-4e-4).Within(1e-9));
        }

        [Test]
        public void ObservedClock_OfAStarAtRestLagsByTheLightTime()
        {
            var ship = new ShipState(Vec3.Zero, 10.0, Vec3.Zero);
            double lag;
            double seen = StarClock.Observed(StarAt(new Vec3(4, 0, 0), Vec3.Zero), ship, out lag);
            Assert.That(lag, Is.EqualTo(4.0).Within(1e-9));
            Assert.That(seen, Is.EqualTo(6.0).Within(1e-9));
        }
    }
}
