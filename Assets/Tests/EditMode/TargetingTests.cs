using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class TargetingTests
    {
        private static Star StarAt(double x, double y, double z, double vx = 0.0, double vy = 0.0, double vz = 0.0)
        {
            return new Star(1, new Vec3(x, y, z), new Vec3(vx, vy, vz), 0f, 0.65f, false, false, null);
        }

        [Test]
        public void Distance_IsTheStraightLineGap()
        {
            var ship = new ShipState();
            Assert.That(Targeting.Distance(ship, StarAt(3, 4, 0)), Is.EqualTo(5.0).Within(1e-12));
        }

        [Test]
        public void Distance_UsesWhereTheStarIsAtTheShipsGalaxyTime()
        {
            // The star starts 5 ly away and recedes at 0.1c. After 10 years it is 6 ly away.
            var ship = new ShipState(Vec3.Zero, 10.0, Vec3.Zero);
            Assert.That(Targeting.Distance(ship, StarAt(5, 0, 0, 0.1, 0, 0)), Is.EqualTo(6.0).Within(1e-12));
        }

        [Test]
        public void RelativeMotion_IsZeroWhenNothingMoves()
        {
            double total, closing, sideways;
            Targeting.RelativeMotion(new ShipState(), StarAt(5, 0, 0), out total, out closing, out sideways);
            Assert.That(total, Is.EqualTo(0.0).Within(1e-12));
            Assert.That(closing, Is.EqualTo(0.0).Within(1e-12));
            Assert.That(sideways, Is.EqualTo(0.0).Within(1e-12));
        }

        [Test]
        public void RelativeMotion_FlyingStraightAtTheStarIsAllClosing()
        {
            double total, closing, sideways;
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.1, 0, 0));
            Targeting.RelativeMotion(ship, StarAt(5, 0, 0), out total, out closing, out sideways);
            Assert.That(total, Is.EqualTo(0.1).Within(1e-9));
            Assert.That(closing, Is.EqualTo(0.1).Within(1e-9));
            Assert.That(sideways, Is.EqualTo(0.0).Within(1e-6));
        }

        [Test]
        public void RelativeMotion_MovingAwayIsNegativeClosing()
        {
            double total, closing, sideways;
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(-0.1, 0, 0));
            Targeting.RelativeMotion(ship, StarAt(5, 0, 0), out total, out closing, out sideways);
            Assert.That(closing, Is.EqualTo(-0.1).Within(1e-9));
        }

        [Test]
        public void RelativeMotion_PassingTheStarIsAllSideways()
        {
            double total, closing, sideways;
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0, 0.1, 0));
            Targeting.RelativeMotion(ship, StarAt(5, 0, 0), out total, out closing, out sideways);
            Assert.That(total, Is.EqualTo(0.1).Within(1e-9));
            Assert.That(closing, Is.EqualTo(0.0).Within(1e-9));
            Assert.That(sideways, Is.EqualTo(0.1).Within(1e-9));
        }

        [Test]
        public void RelativeMotion_ComponentsAddInQuadrature()
        {
            double total, closing, sideways;
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.3, 0.2, 0.1));
            Targeting.RelativeMotion(ship, StarAt(5, 1, 0), out total, out closing, out sideways);
            Assert.That(closing * closing + sideways * sideways, Is.EqualTo(total * total).Within(1e-9));
            Assert.That(sideways, Is.GreaterThan(0.0));
        }

        [Test]
        public void RelativeMotion_SidewaysIsSteadyAtHighGamma()
        {
            // At a gamma near 10000, working sideways out as sqrt(total^2 - closing^2) moved it by 0.3% from frame to frame.
            double a = 6.0 * Units.OneG;
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            var ship = new ShipState();
            ship.Step(new Vec3(0.0, 0.0, -a), Vec3.Zero, 9.9 / a);
            ship.Step(Vec3.Zero, new Vec3(0.02 / frame, 0.0, 0.0), frame);   // the nose a little off the line of travel
            Star star = StarAt(30.0, 0.0, -1e4);
            double lo = double.MaxValue, hi = 0.0;
            for (int i = 0; i < 30; i++)
            {
                ship.Step(new Vec3(0.0, 0.0, -a), Vec3.Zero, frame);
                double total, closing, sideways;
                Targeting.RelativeMotion(ship, star, out total, out closing, out sideways);
                lo = System.Math.Min(lo, sideways);
                hi = System.Math.Max(hi, sideways);
            }
            Assert.That(hi, Is.GreaterThan(0.0));
            Assert.That((hi - lo) / hi, Is.LessThan(1e-5));
        }

        [Test]
        public void RelativeMotion_MatchesTheStarsOwnVelocityWhenTheShipMatchesIt()
        {
            double total, closing, sideways;
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.02, 0.01, 0));
            Targeting.RelativeMotion(ship, StarAt(5, 0, 0, 0.02, 0.01, 0), out total, out closing, out sideways);
            Assert.That(total, Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void RelativeRapidity_KeepsItsPrecisionAtHighGamma()
        {
            // A ship that has burned to a rapidity of 7.5 (gamma about 900), then turned round in many small steps like the
            // autopilot's flip. Working the rapidity out from the speed was wrong here by 4e-5, which is what made long trips miss.
            double a = 6.0 * Units.OneG;
            double phi = 7.5;
            var ship = new ShipState(Vec3.Zero, 0.0);
            ship.Step(new Vec3(0.0, 0.0, -a), Vec3.Zero, phi / a);
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            Vec3 turn = new Vec3(0.0, 40.0 * System.Math.PI / 180.0 * Units.SecondsPerYear, 0.0);
            for (int i = 0; i < 270; i++) ship.Step(Vec3.Zero, turn, frame);
            Assert.That(Targeting.RelativeRapidity(ship, new Vec4(1, 0, 0, 0)), Is.EqualTo(phi).Within(1e-7));
        }

        [Test]
        public void RelativeSpeed_AgainstTheGalaxyIsTheShipsSpeed()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.3, 0, 0));
            Assert.That(Targeting.RelativeSpeed(ship, new Vec4(1, 0, 0, 0)), Is.EqualTo(0.3).Within(1e-9));
        }

        [Test]
        public void RelativeSpeed_IsZeroWhenShipAndTargetMoveTogether()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0, 7e-5, 0));
            Assert.That(Targeting.RelativeSpeed(ship, Targeting.FourVelocity(new Vec3(0, 7e-5, 0))), Is.EqualTo(0.0).Within(1e-12));
        }

        [Test]
        public void RelativeSpeed_AddsRelativisticallyForHeadOnMotion()
        {
            // 0.5 c toward each other is 0.8 c, not 1 c.
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.5, 0, 0));
            Assert.That(Targeting.RelativeSpeed(ship, Targeting.FourVelocity(new Vec3(-0.5, 0, 0))), Is.EqualTo(0.8).Within(1e-9));
        }

        [Test]
        public void DirectionInShip_AtRestIsTheLineToTheStarInShipAxes()
        {
            var ship = new ShipState();
            Vec3 d;
            Assert.That(Targeting.DirectionInShip(ship, StarAt(0, 0, -5), out d), Is.True);
            Assert.That(d.Z, Is.EqualTo(-1.0).Within(1e-12));
            Assert.That(Targeting.DirectionInShip(ship, StarAt(5, 0, 0), out d), Is.True);
            Assert.That(d.X, Is.EqualTo(1.0).Within(1e-12));
        }

        [Test]
        public void DirectionInShip_ALineAlongTheMotionStaysAlongTheMotion()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.8, 0, 0));
            Vec3 d;
            Assert.That(Targeting.DirectionInShip(ship, StarAt(10, 0, 0), out d), Is.True);
            Assert.That(d.X, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void DirectionInShip_IsFalseOnTopOfTheStar()
        {
            Vec3 d;
            Assert.That(Targeting.DirectionInShip(new ShipState(), StarAt(0, 0, 0), out d), Is.False);
        }
    }
}
