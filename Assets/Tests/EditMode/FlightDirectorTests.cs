using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class FlightDirectorTests
    {
        private static DirectorSettings Settings()
        {
            return new DirectorSettings
            {
                FullAcceleration = 10.0 * Units.OneG,
                Throttle = 0.6,
                StandoffLy = 0.3 * 0.0001 * StationCatalogue.AuInLightYears,
                StopSpeed = 1.0 / Units.MetersPerSecondPerC,
                TurnRadiansPerSecond = 40.0 * Math.PI / 180.0,
                TurnGain = 3.0,
                AlignRadians = 0.001 * Math.PI / 180.0,
                MaxGamma = 10000.0,
                MinBurnSeconds = 2.0,
                MaxTurnSeconds = 20.0
            };
        }

        // Plays the director the way the game does: turns in real time (a sixtieth of a second a frame), burns in one go.
        private static FlightDirector Fly(ShipState ship, Star target, bool stopOnly = false)
        {
            var director = new FlightDirector(Settings());
            director.Begin(ship, target, stopOnly);
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            for (int guard = 0; guard < 400000 && !director.Finished; guard++)
            {
                double dTau = director.NeedsRealTime ? frame : (director.PhaseYearsLeft > 0.0 ? director.PhaseYearsLeft : frame);
                director.Advance(ship, target, dTau);
            }
            return director;
        }

        // A ship at rest, facing the target, 1.3 standoff distances from it.
        private static void AtRestAt1p3Standoffs(out ShipState ship, out Star target)
        {
            ship = new ShipState(Vec3.Zero, 0.0);
            target = new Star(1, new Vec3(0.0, 0.0, -1.3 * Settings().StandoffLy), Vec3.Zero, 0f, 0.65f, false, false, null);
        }

        [Test]
        public void ByDefaultAShipAtRestWithin1p5StandoffsHasArrived()
        {
            ShipState ship; Star target;
            AtRestAt1p3Standoffs(out ship, out target);
            var director = new FlightDirector(Settings());
            director.Begin(ship, target);
            Assert.That(director.Phase, Is.EqualTo(DirectorPhase.Done));
        }

        [Test]
        public void AShipAtRestOutsideTheArrivalDistanceHasNotArrivedAndMovesIn()
        {
            ShipState ship; Star target;
            AtRestAt1p3Standoffs(out ship, out target);
            DirectorSettings s = Settings();
            s.ArrivalLy = 1.1 * s.StandoffLy;
            var director = new FlightDirector(s);
            director.Begin(ship, target);
            Assert.That(director.Phase, Is.Not.EqualTo(DirectorPhase.Done));
            Assert.That(director.Phase, Is.Not.EqualTo(DirectorPhase.FaceTurn));
            Assert.That(director.Phase, Is.EqualTo(DirectorPhase.AimTurn));
        }

        [Test]
        public void AShipAtRestInsideTheArrivalDistanceHasArrived()
        {
            ShipState ship; Star target;
            AtRestAt1p3Standoffs(out ship, out target);
            DirectorSettings s = Settings();
            s.ArrivalLy = 1.4 * s.StandoffLy;
            var director = new FlightDirector(s);
            director.Begin(ship, target);
            Assert.That(director.Phase, Is.EqualTo(DirectorPhase.Done));
        }

        [Test]
        public void FliesToAStationaryTargetAndStopsAtTheMark()
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            var target = new Star(1, new Vec3(3.4, 2.1, -1.4), Vec3.Zero, 0f, 0.65f, false, false, null);
            FlightDirector d = Fly(ship, target);
            Assert.That(d.Phase, Is.EqualTo(DirectorPhase.Done));
            Assert.That(Targeting.Distance(ship, target), Is.LessThanOrEqualTo(1.5 * Settings().StandoffLy));
            Assert.That(Targeting.RelativeSpeed(ship, Targeting.FourVelocity(Vec3.Zero)), Is.LessThan(Settings().StopSpeed));
        }

        [Test]
        public void TheLastActionIsToTurnAndFaceTheTarget()
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            var target = new Star(1, new Vec3(3.4, 2.1, -1.4), Vec3.Zero, 0f, 0.65f, false, false, null);
            FlightDirector d = Fly(ship, target);
            Assert.That(d.Phase, Is.EqualTo(DirectorPhase.Done));
            Vec3 look;
            Assert.That(Targeting.DirectionInShip(ship, target, out look), Is.True);
            double angle = Math.Acos(Math.Max(-1.0, Math.Min(1.0, -look.Z)));
            Assert.That(angle, Is.LessThanOrEqualTo(Settings().AlignRadians * 1.5));
        }

        [Test]
        public void ItDoesNotFinishWhileStillTurningToFaceTheTarget()
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            var target = new Star(1, new Vec3(3.4, 2.1, -1.4), Vec3.Zero, 0f, 0.65f, false, false, null);
            var director = new FlightDirector(Settings());
            director.Begin(ship, target);
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            bool sawFaceTurn = false;
            for (int guard = 0; guard < 400000 && !director.Finished; guard++)
            {
                if (director.Phase == DirectorPhase.FaceTurn) { sawFaceTurn = true; Assert.That(director.NeedsRealTime, Is.True); }
                double dTau = director.NeedsRealTime ? frame : (director.PhaseYearsLeft > 0.0 ? director.PhaseYearsLeft : frame);
                director.Advance(ship, target, dTau);
            }
            Assert.That(sawFaceTurn, Is.True);
        }

        [Test]
        public void FliesToAMovingTargetAndMatchesItsVelocity()
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            Vec3 v = new Vec3(-3.9e-5, 6.8e-5, 5.5e-5);
            var target = new Star(1, new Vec3(3.4, 2.1, -1.4), v, 0f, 0.65f, false, false, null);
            FlightDirector d = Fly(ship, target);
            Assert.That(d.Phase, Is.EqualTo(DirectorPhase.Done));
            Assert.That(Targeting.Distance(ship, target), Is.LessThanOrEqualTo(1.5 * Settings().StandoffLy));
            Assert.That(Targeting.RelativeSpeed(ship, Targeting.FourVelocity(v)), Is.LessThan(Settings().StopSpeed));
        }

        [Test]
        public void StopOnlyBringsAMovingShipToRestRelativeToTheTarget()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.3, 0.0, 0.0));
            var target = new Star(1, new Vec3(30.0, 21.0, -14.0), Vec3.Zero, 0f, 0.65f, false, false, null);
            FlightDirector d = Fly(ship, target, true);
            Assert.That(d.Phase, Is.EqualTo(DirectorPhase.Done));
            Assert.That(Targeting.RelativeSpeed(ship, Targeting.FourVelocity(Vec3.Zero)), Is.LessThan(Settings().StopSpeed));
        }

        [Test]
        public void StopOnlyDoesNotFlyToTheTargetOrTurnToFaceIt()
        {
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.3, 0.0, 0.0));
            var target = new Star(1, new Vec3(30.0, 21.0, -14.0), Vec3.Zero, 0f, 0.65f, false, false, null);
            var director = new FlightDirector(Settings());
            director.Begin(ship, target, true);
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            for (int guard = 0; guard < 400000 && !director.Finished; guard++)
            {
                Assert.That(director.Phase, Is.Not.EqualTo(DirectorPhase.AimTurn));
                Assert.That(director.Phase, Is.Not.EqualTo(DirectorPhase.AccelBurn));
                Assert.That(director.Phase, Is.Not.EqualTo(DirectorPhase.FaceTurn));
                double dTau = director.NeedsRealTime ? frame : (director.PhaseYearsLeft > 0.0 ? director.PhaseYearsLeft : frame);
                director.Advance(ship, target, dTau);
            }
            Assert.That(director.Phase, Is.EqualTo(DirectorPhase.Done));
            Assert.That(Targeting.Distance(ship, target), Is.GreaterThan(1.0));
        }

        [Test]
        public void StopOnlyFinishesAtOnceWhenAlreadyAtRest()
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            var target = new Star(1, new Vec3(30.0, 21.0, -14.0), Vec3.Zero, 0f, 0.65f, false, false, null);
            var director = new FlightDirector(Settings());
            director.Begin(ship, target, true);
            Assert.That(director.Phase, Is.EqualTo(DirectorPhase.Done));
        }
    }
}
