using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class LandingAssistTests
    {
        private static readonly Vec3 Up = new Vec3(0, 0, 1);
        private static LandingAssistSettings Settings() { return new LandingAssistSettings(); }

        private static Vec3 Pull(Vec3 shipFromPad, Vec3 velocity, out double strength)
        {
            return LandingAssist.Pull(shipFromPad, Up, velocity, Settings(), out strength);
        }

        [Test]
        public void OnTheAxisAndAtRest_ThereIsNoPull()
        {
            double strength;
            Vec3 pull = Pull(new Vec3(0, 0, 2000), Vec3.Zero, out strength);
            Assert.That(pull.Length, Is.EqualTo(0.0).Within(1e-12));
            Assert.That(strength, Is.GreaterThan(0.0));
        }

        [Test]
        public void ASidewaysErrorIsPulledTowardTheAxis_AndNeverUpOrDown()
        {
            double strength;
            Vec3 pull = Pull(new Vec3(800, -300, 2000), Vec3.Zero, out strength);
            Assert.That(strength, Is.GreaterThan(0.0));
            Assert.That(pull.X, Is.LessThan(0.0));
            Assert.That(pull.Y, Is.GreaterThan(0.0));
            Assert.That(pull.Z, Is.EqualTo(0.0).Within(1e-12));
            // straight back toward the axis
            Assert.That(pull.X / pull.Y, Is.EqualTo(800.0 / -300.0).Within(1e-9));
        }

        [Test]
        public void SidewaysDriftIsSlowed()
        {
            double strength;
            Vec3 pull = Pull(new Vec3(0, 0, 2000), new Vec3(10, 0, -5), out strength);
            Assert.That(pull.X, Is.LessThan(0.0), "against the sideways drift");
            Assert.That(pull.Z, Is.EqualTo(0.0).Within(1e-12), "the speed toward the pad is the player's");
        }

        [Test]
        public void NothingOutsideTheColumn()
        {
            double strength;
            Assert.That(Pull(new Vec3(0, 0, -10), Vec3.Zero, out strength).Length, Is.EqualTo(0.0), "below the pad");
            Assert.That(Pull(new Vec3(1000, 0, 11000), Vec3.Zero, out strength).Length, Is.EqualTo(0.0), "above the top");
            Assert.That(Pull(new Vec3(4000, 0, 0), Vec3.Zero, out strength).Length, Is.EqualTo(0.0), "outside the base radius");
            Assert.That(strength, Is.EqualTo(0.0));
        }

        [Test]
        public void TheColumnOpensUpwards()
        {
            double strength;
            Vec3 low = Pull(new Vec3(5000, 0, 100), Vec3.Zero, out strength);
            Assert.That(low.Length, Is.EqualTo(0.0), "too far out at the pad");
            Vec3 high = Pull(new Vec3(5000, 0, 6000), Vec3.Zero, out strength);
            Assert.That(strength, Is.GreaterThan(0.0), "inside the cone higher up");
            Assert.That(high.X, Is.LessThan(0.0));
        }

        [Test]
        public void TooFastGetsNoHelp_AndHelpFadesInAsTheShipSlows()
        {
            double fast, middle, slow;
            Assert.That(Pull(new Vec3(500, 0, 1000), new Vec3(0, 0, -250), out fast).Length, Is.EqualTo(0.0));
            Pull(new Vec3(500, 0, 1000), new Vec3(0, 0, -150), out middle);
            Pull(new Vec3(500, 0, 1000), new Vec3(0, 0, -50), out slow);
            Assert.That(fast, Is.EqualTo(0.0));
            Assert.That(middle, Is.GreaterThan(0.0).And.LessThan(slow));
            Assert.That(slow, Is.EqualTo(Pull_StrengthWithNoSpeed()).Within(1e-9), "full help at half the limit or less");
        }

        private static double Pull_StrengthWithNoSpeed()
        {
            double s;
            Pull(new Vec3(500, 0, 1000), Vec3.Zero, out s);
            return s;
        }

        [Test]
        public void ThePullIsNeverMoreThanTheLimit()
        {
            var settings = Settings();
            double strength;
            Vec3 pull = LandingAssist.Pull(new Vec3(2900, 0, 100), Up, new Vec3(-90, 0, 0), settings, out strength);
            Assert.That(pull.Length, Is.LessThanOrEqualTo(settings.MaxAccelerationG * Units.StandardGravity * 1.0000001));
            Assert.That(pull.Length, Is.GreaterThan(0.0));
        }

        [Test]
        public void ThePullFadesToNothingAtTheEdgeAndTheTop()
        {
            double edge, top, inside;
            Vec3 atEdge = Pull(new Vec3(2999.9, 0, 0.0), Vec3.Zero, out edge);
            Vec3 atTop = Pull(new Vec3(100, 0, 9999.9), Vec3.Zero, out top);
            Pull(new Vec3(100, 0, 2000), Vec3.Zero, out inside);
            Assert.That(edge, Is.LessThan(1e-4));
            Assert.That(atEdge.Length, Is.LessThan(1e-3));
            Assert.That(top, Is.LessThan(1e-4));
            Assert.That(atTop.Length, Is.LessThan(1e-3));
            Assert.That(inside, Is.GreaterThan(0.5));
        }

        [Test]
        public void TheUpAxisMayPointAnyWay()
        {
            double strength;
            // Up along +x: height is x, the sideways plane is y and z.
            Vec3 pull = LandingAssist.Pull(new Vec3(2000, 500, 0), new Vec3(1, 0, 0), Vec3.Zero, Settings(), out strength);
            Assert.That(strength, Is.GreaterThan(0.0));
            Assert.That(pull.X, Is.EqualTo(0.0).Within(1e-12));
            Assert.That(pull.Y, Is.LessThan(0.0));
        }

        [Test]
        public void ABadUpOrSettingGivesNoPull()
        {
            double strength;
            Assert.That(LandingAssist.Pull(new Vec3(100, 0, 100), Vec3.Zero, Vec3.Zero, Settings(), out strength).Length, Is.EqualTo(0.0));
            var off = Settings();
            off.MaxAccelerationG = 0.0;
            Assert.That(LandingAssist.Pull(new Vec3(100, 0, 100), Up, Vec3.Zero, off, out strength).Length, Is.EqualTo(0.0));
        }

        [Test]
        public void ADriftingShipSettlesOntoTheAxis()
        {
            // Step the ship under the pull alone, with a sideways error and drift, as the player descends slowly.
            var settings = Settings();
            Vec3 position = new Vec3(2000, -1000, 6000);
            Vec3 velocity = new Vec3(3, 2, -10);   // down at 10 m/s
            const double dt = 0.1;
            for (int i = 0; i < 8000 && position.Z > 100.0; i++)
            {
                double strength;
                Vec3 a = LandingAssist.Pull(position, Up, velocity, settings, out strength);
                velocity = velocity + a * dt;
                position = position + velocity * dt;
            }
            double miss = new Vec3(position.X, position.Y, 0).Length;
            Assert.That(position.Z, Is.LessThanOrEqualTo(100.0), "it came down");
            Assert.That(miss, Is.LessThan(300.0), "close to the axis, from 2.2 km off");
        }

        [Test]
        public void TheStrongestPadWins()
        {
            var pads = new List<LandingPad>
            {
                new LandingPad(new Vec3(50000, 0, 0), Up),
                new LandingPad(new Vec3(-50000, 0, 0), Up),
            };
            double strength;
            // Above the second pad and a little to one side of it.
            Vec3 pull = LandingAssist.PullFromPads(pads, new Vec3(-50500, 0, 1000), Vec3.Zero, Settings(), out strength);
            Assert.That(strength, Is.GreaterThan(0.0));
            Assert.That(pull.X, Is.GreaterThan(0.0), "toward the second pad's axis, which is to the east of the ship");

            Vec3 none = LandingAssist.PullFromPads(pads, new Vec3(0, 0, 1000), Vec3.Zero, Settings(), out strength);
            Assert.That(none.Length, Is.EqualTo(0.0));
            Assert.That(strength, Is.EqualTo(0.0));
        }
    }
}
