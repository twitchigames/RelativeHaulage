using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class ReactionDriveTests
    {
        private static readonly double G = Units.OneG;

        [Test]
        public void NoKeys_GiveNoPush()
        {
            double level;
            Vec3 push = ReactionDrive.Push(0, 0, 0, 1.0, out level);
            Assert.That(push.Length, Is.EqualTo(0.0));
            Assert.That(level, Is.EqualTo(0.0));
        }

        [Test]
        public void EachDirectionPushesAlongItsOwnShipAxis()
        {
            double level;
            Assert.That(ReactionDrive.Push(1, 0, 0, 1.0, out level).Z, Is.EqualTo(-G).Within(1e-12), "forward is the nose, minus z");
            Assert.That(ReactionDrive.Push(-1, 0, 0, 1.0, out level).Z, Is.EqualTo(G).Within(1e-12), "back");
            Assert.That(ReactionDrive.Push(0, 1, 0, 1.0, out level).X, Is.EqualTo(G).Within(1e-12), "right is plus x");
            Assert.That(ReactionDrive.Push(0, -1, 0, 1.0, out level).X, Is.EqualTo(-G).Within(1e-12), "left");
            Assert.That(ReactionDrive.Push(0, 0, 1, 1.0, out level).Y, Is.EqualTo(G).Within(1e-12), "up is plus y");
            Assert.That(ReactionDrive.Push(0, 0, -1, 1.0, out level).Y, Is.EqualTo(-G).Within(1e-12), "down");
            Assert.That(level, Is.EqualTo(1.0));
        }

        [Test]
        public void ADiagonalIsNoStrongerThanAStraightPush()
        {
            double level;
            Vec3 push = ReactionDrive.Push(1, 1, 1, 1.0, out level);
            Assert.That(push.Length, Is.EqualTo(G).Within(1e-12));
            Assert.That(level, Is.EqualTo(1.0));
        }

        [Test]
        public void TheAccelerationIsScaledByTheSetting()
        {
            double level;
            Assert.That(ReactionDrive.Push(0, 1, 0, 2.5, out level).X, Is.EqualTo(2.5 * G).Within(1e-12));
        }

        [Test]
        public void AHalfAxisIsAHalfPush_AndAHalfLevel()
        {
            double level;
            Vec3 push = ReactionDrive.Push(0.5, 0, 0, 2.0, out level);
            Assert.That(push.Z, Is.EqualTo(-G).Within(1e-12));
            Assert.That(level, Is.EqualTo(0.5).Within(1e-12));
        }

        [Test]
        public void AxesAreClamped_AndNanIsIgnored()
        {
            double level;
            Assert.That(ReactionDrive.Push(5, 0, 0, 1.0, out level).Z, Is.EqualTo(-G).Within(1e-12));
            Assert.That(ReactionDrive.Push(double.NaN, 1, 0, 1.0, out level).X, Is.EqualTo(G).Within(1e-12));
        }

        [Test]
        public void ZeroOrNegativeAcceleration_GivesNoPush()
        {
            double level;
            Assert.That(ReactionDrive.Push(1, 1, 1, 0.0, out level).Length, Is.EqualTo(0.0));
            Assert.That(level, Is.EqualTo(0.0));
            Assert.That(ReactionDrive.Push(1, 0, 0, -1.0, out level).Length, Is.EqualTo(0.0));
        }

        [Test]
        public void AShipPushedSidewaysForAnHour_GainsAboutGTimesTimeAlongThatAxis()
        {
            var ship = new ShipState();
            double level;
            Vec3 push = ReactionDrive.Push(0, 1, 0, 1.0, out level);
            double hour = 3600.0 / Units.SecondsPerYear;
            for (int i = 0; i < 360; i++) ship.Step(push, Vec3.Zero, hour / 360.0);

            Assert.That(ship.Velocity.X, Is.EqualTo(G * hour).Within(G * hour * 1e-6));
            Assert.That(ship.Velocity.Y, Is.EqualTo(0.0).Within(1e-15));
            Assert.That(ship.Velocity.Z, Is.EqualTo(0.0).Within(1e-15));
        }

        [Test]
        public void AForwardPushAddsToTheMainDrive()
        {
            var ship = new ShipState();
            double level;
            Vec3 reaction = ReactionDrive.Push(1, 0, 0, 1.0, out level);
            Vec3 main = new Vec3(0.0, 0.0, -G);
            ship.Step(main + reaction, Vec3.Zero, 1e-4);

            var alone = new ShipState();
            alone.Step(main, Vec3.Zero, 1e-4);
            Assert.That(ship.Speed, Is.EqualTo(2.0 * alone.Speed).Within(alone.Speed * 1e-6));
        }

        [Test]
        public void ReactionDrivesDrawPowerOnlyWhileFiring_InProportionToThePush()
        {
            var settings = new PowerSettings();
            double baseLoad = settings.LifeSupportWatts + settings.SystemsWatts;

            var idle = new PowerSystem(settings);
            idle.Step(1e-6, 1.0);
            Assert.That(idle.ReactionWatts, Is.EqualTo(0.0));
            Assert.That(idle.LoadWatts, Is.EqualTo(baseLoad).Within(1.0));

            var half = new PowerSystem(settings);
            half.Step(1e-6, 1.0, 0.5);
            Assert.That(half.ReactionWatts, Is.EqualTo(0.5 * settings.ReactionDriveWatts).Within(1.0));
            Assert.That(half.LoadWatts, Is.EqualTo(baseLoad + 0.5 * settings.ReactionDriveWatts).Within(1.0));

            var full = new PowerSystem(settings);
            full.Step(1e-6, 1.0, 1.0);
            Assert.That(full.LoadWatts, Is.EqualTo(baseLoad + settings.ReactionDriveWatts).Within(1.0));
        }

        [Test]
        public void TheReactionLevelIsHeldBetweenZeroAndOne()
        {
            var settings = new PowerSettings();
            var power = new PowerSystem(settings);
            power.Step(1e-6, 1.0, 7.0);
            Assert.That(power.ReactionWatts, Is.EqualTo(settings.ReactionDriveWatts).Within(1.0));
            power.Step(1e-6, 1.0, -3.0);
            Assert.That(power.ReactionWatts, Is.EqualTo(0.0));
        }
    }
}
