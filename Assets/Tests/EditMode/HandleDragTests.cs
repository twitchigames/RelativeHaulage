using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class HandleDragTests
    {
        private static readonly Vec3 X = new Vec3(1, 0, 0), Y = new Vec3(0, 1, 0), Z = new Vec3(0, 0, 1);

        [Test]
        public void TheArrowFollowsTheMouse()
        {
            double along;
            Vec3 centre = new Vec3(5, 2, 0), eye = new Vec3(0, 0, 100), target = centre + X * 30;
            Assert.IsTrue(HandleDrag.TryAlong(eye, (target - eye).Normalized(), centre, X, out along));
            Assert.AreEqual(30.0, along, 1e-9);
            Assert.IsFalse(HandleDrag.TryAlong(eye, new Vec3(0, 0, -1), centre, Z, out along), "straight along the arrow");
        }

        [Test]
        public void TheCircleGivesTheAngleOfThePlaceUnderTheMouse()
        {
            foreach (Vec3 axis in new[] { X, Y, Z, new Vec3(1, 2, 3).Normalized() })
                foreach (double wanted in new[] { -3.0, -1.0, 0.0, 2.5 })
                {
                    Vec3 centre = new Vec3(3, -4, 5), eye = centre + axis * 80 + HandleDrag.Across(axis) * 20, place = HandleDrag.OnCircle(centre, axis, 10, wanted);
                    double angle;
                    Assert.IsTrue(HandleDrag.TryAngle(eye, (place - eye).Normalized(), centre, axis, out angle));
                    Assert.AreEqual(0.0, HandleDrag.Between(wanted, angle), 1e-9);
                }
        }

        [Test]
        public void ACircleSeenFromItsEdgeGivesNoAngle()
        {
            double angle;
            Assert.IsFalse(HandleDrag.TryAngle(new Vec3(0, 0, 50), new Vec3(0, 0, -1), Vec3.Zero, X, out angle));
        }

        [Test]
        public void TurningPastHalfATurnGoesOn() { Assert.AreEqual(0.2, HandleDrag.Between(Math.PI - 0.1, -Math.PI + 0.1), 1e-9); }

        [TestCase(0.7, 0.5)]
        [TestCase(1.0, 1.0)]
        [TestCase(37.0, 20.0)]
        [TestCase(80.0, 50.0)]
        public void StepsAreRoundNumbers(double longest, double expected) { Assert.AreEqual(expected, HandleDrag.NeatStep(longest), 1e-9); }
    }
}
