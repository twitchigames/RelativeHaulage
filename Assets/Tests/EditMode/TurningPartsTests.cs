using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class TurningPartsTests
    {
        private static double TurnSeconds(double radius) { return 2.0 * Math.PI / TurningParts.RadiansPerSecond(radius); }

        // ---- Names ----

        [TestCase("ROT_X_wheel", 1, 0, 0)]
        [TestCase("ROT_Y_outer_ring", 0, 1, 0)]
        [TestCase("ROT_Z_drill_2", 0, 0, 1)]
        [TestCase("rot_z_drill", 0, 0, 1)]
        [TestCase("ROT_Y", 0, 1, 0)]
        public void TheLetterInTheNameIsTheAxis(string name, double x, double y, double z)
        {
            Vec3 axis;
            Assert.That(TurningParts.TryAxis(name, out axis), Is.True);
            Assert.That((axis - new Vec3(x, y, z)).Length, Is.EqualTo(0.0));
        }

        [TestCase("station_core")]
        [TestCase("ROT_")]
        [TestCase("ROT_Yard_crane")]
        [TestCase("ROT_W_wheel")]
        [TestCase("")]
        [TestCase(null)]
        public void OtherPartsStandStill(string name)
        {
            Vec3 axis;
            Assert.That(TurningParts.TryAxis(name, out axis), Is.False);
        }

        [Test]
        public void APieceBelongsToThePartItIsNamedAfter()
        {
            string[] names = { "ROT_Y_ring_1_glass", "ROT_Y_ring_1", "ROT_Y_ring_10", "ROT_Y_ring_1_glass_frame" };
            Assert.That(TurningParts.WholeOf("ROT_Y_ring_1_glass", names), Is.EqualTo("ROT_Y_ring_1"));
            Assert.That(TurningParts.WholeOf("ROT_Y_ring_1_glass_frame", names), Is.EqualTo("ROT_Y_ring_1"));
            Assert.That(TurningParts.WholeOf("ROT_Y_ring_1", names), Is.EqualTo("ROT_Y_ring_1"));
            Assert.That(TurningParts.WholeOf("ROT_Y_ring_10", names), Is.EqualTo("ROT_Y_ring_10"));
        }

        [Test]
        public void ANumberedPartIsAPartOfItsOwn()
        {
            string[] names = { "ROT_Z_drill", "ROT_Z_drill_2", "ROT_Z_drill_2_tip", "ROT_Z_drill_tip" };
            Assert.That(TurningParts.WholeOf("ROT_Z_drill_2", names), Is.EqualTo("ROT_Z_drill_2"));
            Assert.That(TurningParts.WholeOf("ROT_Z_drill_2_tip", names), Is.EqualTo("ROT_Z_drill_2"));
            Assert.That(TurningParts.WholeOf("ROT_Z_drill_tip", names), Is.EqualTo("ROT_Z_drill"));
        }

        [TestCase("ROT_Y_ring_glass", "ROT_Y_ring", true)]
        [TestCase("ROT_Y_ring_1", "ROT_Y_ring", true)]
        [TestCase("ROT_Z_drill", "ROT_Y_ring", false)]
        [TestCase("ROT_Y_ringlet", "ROT_Y_ring", false)]
        public void APieceThatHangsOnItsPartIsCarriedByIt(string name, string parent, bool carried)
        {
            Assert.That(TurningParts.IsCarriedBy(name, parent), Is.EqualTo(carried));
        }

        // ---- Speed ----

        [Test]
        public void TheRadiusIsMeasuredAwayFromTheAxis()
        {
            Vec3 min = new Vec3(-567, -64, -570), max = new Vec3(567, 64, 570);
            Assert.That(TurningParts.RadiusAbout(new Vec3(0, 1, 0), min, max), Is.EqualTo(570.0));
            Assert.That(TurningParts.RadiusAbout(new Vec3(0, 0, 1), min, max), Is.EqualTo(567.0));
        }

        [Test]
        public void AKilometreRingTurnsAboutOnceAMinute()
        {
            Assert.That(TurnSeconds(1064.0), Is.EqualTo(65.4).Within(0.1));
            Assert.That(TurnSeconds(1064.0), Is.GreaterThan(TurnSeconds(100.0)));
        }

        [Test]
        public void ThePushAtTheRimIsOneG()
        {
            const double radius = 250.0;
            double w = TurningParts.RadiansPerSecond(radius);
            Assert.That(w * w * radius, Is.EqualTo(Units.StandardGravity).Within(1e-9));
        }

        [Test]
        public void APartWithNoSizeStandsStill() { Assert.That(TurningParts.RadiansPerSecond(0.0), Is.EqualTo(0.0)); }

        [Test]
        public void AMirroredBoxHasTheSameRadius()
        {
            Assert.That(TurningParts.RadiusAbout(new Vec3(0, 1, 0), new Vec3(567, -64, -570), new Vec3(-567, 64, 570)), Is.EqualTo(570.0));
        }

        // ---- Time ----

        [Test]
        public void ItTurnsWithTheShipsTime()
        {
            Assert.That(TurningParts.Step(0.1, 0.02, 0.02), Is.EqualTo(0.002).Within(1e-12));
            Assert.That(TurningParts.Step(0.1, 0.04, 0.02), Is.EqualTo(0.004).Within(1e-12));
        }

        [Test]
        public void AFastTimeRateNeverMakesItFlicker()
        {
            Assert.That(TurningParts.Step(0.1, 3600.0, 0.02), Is.EqualTo(TurningParts.MaxRadiansPerRealSecond * 0.02).Within(1e-12));
        }

        [Test]
        public void ItNeverTurnsBack() { Assert.That(TurningParts.Step(0.1, -5.0, 0.02), Is.EqualTo(0.0)); }
    }
}
