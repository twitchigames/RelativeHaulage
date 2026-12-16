using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class ShipStateTests
    {
        private const double Tol = 1e-9;
        private static readonly double A = Units.OneG;

        // Run many small steps with a fixed thrust and rotation.
        private static void Run(ShipState ship, Vec3 accel, Vec3 omega, double total, int steps)
        {
            double dTau = total / steps;
            for (int i = 0; i < steps; i++) ship.Step(accel, omega, dTau);
        }

        [Test]
        public void OneG_IsAboutOnePointZeroThreeLyPerYearSquared()
        {
            Assert.That(Units.OneG, Is.EqualTo(1.0323).Within(1e-3));
        }

        [Test]
        public void AtRest_HasUnitGammaAndZeroVelocity()
        {
            var ship = new ShipState();
            Assert.That(ship.Gamma, Is.EqualTo(1.0).Within(1e-15));
            Assert.That(ship.Speed, Is.EqualTo(0.0).Within(1e-15));
            Assert.That(ship.Rapidity, Is.EqualTo(0.0).Within(1e-15));
        }

        [Test]
        public void Constructor_WithVelocity_ReportsThatVelocity()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.6, 0.0, 0.0));
            Assert.That(ship.Gamma, Is.EqualTo(1.25).Within(1e-12));
            Assert.That(ship.Velocity.X, Is.EqualTo(0.6).Within(1e-12));
            Assert.That(ship.Rapidity, Is.EqualTo(Math.Log(2.0)).Within(1e-12));
            Assert.That(ship.LorentzError(), Is.LessThan(1e-12));
        }

        [Test]
        public void Constructor_AtOrAboveLightSpeed_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ShipState(Vec3.Zero, 0.0, new Vec3(1.0, 0.0, 0.0)));
        }

        [Test]
        public void Coasting_AdvancesGalaxyTimeByGammaTimesProperTime()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.6, 0.0, 0.0));
            ship.Coast(2.0);
            Assert.That(ship.ProperTime, Is.EqualTo(2.0).Within(Tol));
            Assert.That(ship.Time, Is.EqualTo(2.5).Within(Tol));        // gamma 1.25 * 2
            Assert.That(ship.Position.X, Is.EqualTo(1.5).Within(Tol));  // gamma*beta*tau = 0.75 * 2
        }

        [Test]
        public void ConstantThrust_MatchesHyperbolicMotion()
        {
            var ship = new ShipState();
            double tau = 3.0;
            Run(ship, new Vec3(A, 0, 0), Vec3.Zero, tau, 3000);

            double expectedTime = Math.Sinh(A * tau) / A;
            double expectedX = (Math.Cosh(A * tau) - 1.0) / A;

            Assert.That(ship.Time, Is.EqualTo(expectedTime).Within(Tol));
            Assert.That(ship.Position.X, Is.EqualTo(expectedX).Within(Tol));
            Assert.That(ship.Rapidity, Is.EqualTo(A * tau).Within(Tol));
            Assert.That(ship.LorentzError(), Is.LessThan(1e-9));
        }

        [Test]
        public void OutAndBackTrip_ReturnsToStartWithMoreGalaxyTimeThanShipTime()
        {
            // Accelerate, brake to a stop, accelerate home, brake to a stop (the twin paradox).
            var ship = new ShipState();
            double leg = 2.0;
            int steps = 2000;
            Run(ship, new Vec3(A, 0, 0), Vec3.Zero, leg, steps);
            Run(ship, new Vec3(-A, 0, 0), Vec3.Zero, leg, steps);
            Run(ship, new Vec3(-A, 0, 0), Vec3.Zero, leg, steps);
            Run(ship, new Vec3(A, 0, 0), Vec3.Zero, leg, steps);

            Assert.That(ship.ProperTime, Is.EqualTo(4.0 * leg).Within(Tol));
            Assert.That(ship.Time, Is.EqualTo(4.0 * Math.Sinh(A * leg) / A).Within(Tol));
            Assert.That(ship.Time, Is.GreaterThan(ship.ProperTime));
            Assert.That(ship.Position.Length, Is.LessThan(1e-9));
            Assert.That(ship.Speed, Is.LessThan(1e-9));
        }

        [Test]
        public void FlipAndBrake_StopsTheShip()
        {
            // Burn forward, turn the nose round while coasting, burn again: the ship should stop.
            var ship = new ShipState();
            double t = 2.0;
            int steps = 2000;
            Run(ship, new Vec3(A, 0, 0), Vec3.Zero, t, steps);
            Run(ship, Vec3.Zero, new Vec3(0, 0, Math.PI / t), t, steps);  // 180 degrees about z
            Run(ship, new Vec3(A, 0, 0), Vec3.Zero, t, steps);

            Assert.That(ship.Gamma, Is.EqualTo(1.0).Within(1e-9));
            Assert.That(ship.Speed, Is.LessThan(1e-9));
            Assert.That(ship.Position.X, Is.GreaterThan(0.0));
        }

        // The direction the nose points in, as a galaxy-frame space vector. Forward is the ship's -z axis.
        private static Vec3 Nose(ShipState ship)
        {
            Vec4 z = ship.Axis(2);
            return new Vec3(-z.X, -z.Y, -z.Z);
        }

        [Test]
        public void FaceAtRest_PointsTheNoseAtTheDirection()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, Vec3.Zero);
            Vec3 want = new Vec3(0.3, -0.5, 0.8).Normalized();
            ship.FaceAtRest(new Vec3(3.0, -5.0, 8.0));
            Vec3 nose = Nose(ship);
            Assert.That(nose.X, Is.EqualTo(want.X).Within(1e-9));
            Assert.That(nose.Y, Is.EqualTo(want.Y).Within(1e-9));
            Assert.That(nose.Z, Is.EqualTo(want.Z).Within(1e-9));
        }

        [Test]
        public void FaceAtRest_HandlesStraightAheadAndStraightBehind()
        {
            var ahead = new ShipState(Vec3.Zero, 0.0, Vec3.Zero);
            ahead.FaceAtRest(new Vec3(0.0, 0.0, -2.0));   // the nose already points along -z
            Assert.That(Nose(ahead).Z, Is.EqualTo(-1.0).Within(1e-9));

            var behind = new ShipState(Vec3.Zero, 0.0, Vec3.Zero);
            behind.FaceAtRest(new Vec3(0.0, 0.0, 2.0));
            Assert.That(Nose(behind).Z, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void FaceAtRest_KeepsTheAxesOrthonormalAndTheShipAtRest()
        {
            var ship = new ShipState(new Vec3(1.0, 2.0, 3.0), 4.0, Vec3.Zero);
            ship.FaceAtRest(new Vec3(-1.0, 4.0, 2.0));
            Assert.That(ship.Speed, Is.LessThan(1e-12));
            Assert.That(ship.Gamma, Is.EqualTo(1.0).Within(1e-12));
            Vec3 x = new Vec3(ship.Axis(0).X, ship.Axis(0).Y, ship.Axis(0).Z);
            Vec3 z = new Vec3(ship.Axis(2).X, ship.Axis(2).Y, ship.Axis(2).Z);
            Assert.That(x.Dot(z), Is.EqualTo(0.0).Within(1e-12));
            Assert.That(x.Length, Is.EqualTo(1.0).Within(1e-12));
            Assert.That(ship.Position.X, Is.EqualTo(1.0));
        }

        [Test]
        public void FaceAtRest_RefusesAMovingShip()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.5, 0.0, 0.0));
            Assert.Throws<InvalidOperationException>(() => ship.FaceAtRest(new Vec3(1.0, 0.0, 0.0)));
        }

        [Test]
        public void Rotation_ChangesTheAxesButNotTheVelocity()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.6, 0.0, 0.0));
            Vec4 before = ship.Axis(0);

            // A single step: two half-rotations of 90 degrees about z make 180 degrees in total.
            ship.Step(Vec3.Zero, new Vec3(0, 0, Math.PI), 1.0);

            Assert.That(ship.Velocity.X, Is.EqualTo(0.6).Within(1e-12));
            Assert.That(ship.Velocity.Y, Is.EqualTo(0.0).Within(1e-12));

            Vec4 after = ship.Axis(0);
            // The axis is a 4-vector, so turning the ship through 180 degrees about z negates all of it.
            Assert.That(after.T, Is.EqualTo(-before.T).Within(1e-12));
            Assert.That(after.X, Is.EqualTo(-before.X).Within(1e-12));
            Assert.That(after.Y, Is.EqualTo(-before.Y).Within(1e-12));
        }

        [Test]
        public void PerpendicularBoosts_ProduceTheThomasWignerRotation()
        {
            // Boost along x, then along y (both in the ship's own frame).
            double phi1 = 1.2, phi2 = 0.9;
            var ship = new ShipState();
            ship.Step(new Vec3(1, 0, 0), Vec3.Zero, phi1);
            ship.Step(new Vec3(0, 1, 0), Vec3.Zero, phi2);

            // Remove the pure boost to the final velocity; what is left is a rotation of the axes.
            Vec4 u = ship.FourVelocity;
            Vec4 w = ApplyInverseBoost(u, ship.Axis(0));
            double angle = Math.Atan2(w.Y, w.X);

            double expected = Math.Atan(Math.Sinh(phi1) * Math.Sinh(phi2) / (Math.Cosh(phi1) + Math.Cosh(phi2)));
            Assert.That(Math.Abs(angle), Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void LongRun_StaysLorentzValidAndCleanupFixesTheRest()
        {
            var rng = new Random(1);
            var ship = new ShipState();
            var omega = new Vec3(0.1, 0.2, 0.3);
            for (int i = 0; i < 20000; i++)
            {
                var a = new Vec3(
                    2.0 * (rng.NextDouble() - 0.5) * 1.5,
                    2.0 * (rng.NextDouble() - 0.5) * 1.5,
                    0.5 * rng.NextDouble());
                ship.Step(a, omega, 1e-3);
            }

            Assert.That(ship.Gamma, Is.GreaterThan(1.0));
            Assert.That(ship.LorentzError(), Is.LessThan(1e-8));

            ship.Reorthonormalise();
            Assert.That(ship.LorentzError(), Is.LessThan(1e-10));
        }

        [Test]
        public void ToShipFrame_InvertsToGalaxyFrame()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.3, 0.4, 0.0));
            ship.Step(new Vec3(0.5, -0.2, 0.1), new Vec3(0.3, 0.1, -0.2), 1.5);

            var v = new Vec4(1.0, 0.2, -0.3, 0.5);
            Vec4 galaxy = ship.ToGalaxyFrame(v);
            Vec4 back = ship.ToShipFrame(galaxy);

            Assert.That(back.T, Is.EqualTo(v.T).Within(1e-12));
            Assert.That(back.X, Is.EqualTo(v.X).Within(1e-12));
            Assert.That(back.Y, Is.EqualTo(v.Y).Within(1e-12));
            Assert.That(back.Z, Is.EqualTo(v.Z).Within(1e-12));
            Assert.That(galaxy.Dot(galaxy), Is.EqualTo(v.Dot(v)).Within(1e-12)); // interval is invariant
        }

        [Test]
        public void Clone_IsIndependentOfTheOriginal()
        {
            var ship = new ShipState();
            ship.Step(new Vec3(A, 0, 0), Vec3.Zero, 1.0);
            ShipState copy = ship.Clone();
            double gammaBefore = copy.Gamma;

            ship.Step(new Vec3(A, 0, 0), Vec3.Zero, 1.0);

            Assert.That(copy.Gamma, Is.EqualTo(gammaBefore));
            Assert.That(ship.Gamma, Is.GreaterThan(copy.Gamma));
        }

        [Test]
        public void NegativeStep_Throws()
        {
            var ship = new ShipState();
            Assert.Throws<ArgumentOutOfRangeException>(() => ship.Step(Vec3.Zero, Vec3.Zero, -1.0));
        }

        // Apply the inverse of the pure boost with 4-velocity u to the 4-vector v.
        private static Vec4 ApplyInverseBoost(Vec4 u, Vec4 v)
        {
            Vec3 us = u.Space;
            Vec3 vs = v.Space;
            double k = us.Dot(vs) / (1.0 + u.T);
            double t = u.T * v.T - us.Dot(vs);
            return new Vec4(
                t,
                -us.X * v.T + vs.X + us.X * k,
                -us.Y * v.T + vs.Y + us.Y * k,
                -us.Z * v.T + vs.Z + us.Z * k);
        }
    }
}
