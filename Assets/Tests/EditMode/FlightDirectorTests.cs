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
                StandoffLy = 0.3 * 0.0001 * Units.AuInLightYears,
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

        // The angle between the nose and the target at the moment the aiming turn ends and the burn is locked in.
        private static double AimErrorAtLockIn(DirectorSettings s, Vec3 targetPosition, out double distance)
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            var target = new Star(1, targetPosition, Vec3.Zero, 0f, 0.65f, false, false, null);
            var director = new FlightDirector(s);
            director.Begin(ship, target);
            distance = Targeting.Distance(ship, target);
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            for (int guard = 0; guard < 200000 && director.Phase == DirectorPhase.AimTurn; guard++) director.Advance(ship, target, frame);
            Assert.That(director.Phase, Is.Not.EqualTo(DirectorPhase.AimTurn), "the turn should have finished");
            Vec3 look;
            Assert.That(Targeting.DirectionInShip(ship, target, out look), Is.True);
            return Math.Atan2(Math.Sqrt(look.X * look.X + look.Y * look.Y), -look.Z);
        }

        [Test]
        public void ALongTripIsAimedMoreFinelyThanTheLooseTolerance()
        {
            DirectorSettings s = Settings();
            s.AlignRadians = 1.0e-3;
            s.AimMissLy = 1.0e-5;                                  // may miss by 1e-5 ly
            double dist;
            double error = AimErrorAtLockIn(s, new Vec3(0.3, 0.2, -1.0), out dist);   // about 1.06 ly
            double wanted = s.AimMissLy / dist;                    // about 9.4e-6 rad, finer than the 1e-3 loose tolerance
            Assert.That(error, Is.LessThanOrEqualTo(wanted * 1.0001));
            Assert.That(error * dist, Is.LessThanOrEqualTo(s.AimMissLy * 1.0001));
        }

        [Test]
        public void AShortTripKeepsTheLooseTolerance()
        {
            DirectorSettings s = Settings();
            s.AlignRadians = 1.0e-3;
            s.AimMissLy = 1.0e-5;
            double dist;
            double error = AimErrorAtLockIn(s, new Vec3(3.0e-4, 2.0e-4, -1.0e-3), out dist);   // so near that the miss allowed is a huge angle
            Assert.That(error, Is.LessThanOrEqualTo(s.AlignRadians * 1.0001));
            Assert.That(error, Is.GreaterThan(s.AlignRadians * 0.01), "it should not have been aimed far finer than needed");
        }

        [Test]
        public void TheAimNeverGetsFinerThanTheFloor()
        {
            DirectorSettings s = Settings();
            s.AlignRadians = 1.0e-3;
            s.AimMissLy = 1.0e-12;                                 // would be an absurdly fine angle
            s.MinAlignRadians = 1.0e-6;
            double dist;
            double error = AimErrorAtLockIn(s, new Vec3(0.3, 0.2, -1.0), out dist);
            Assert.That(error, Is.LessThanOrEqualTo(1.0e-6 * 1.0001));
            Assert.That(error, Is.GreaterThan(1.0e-8));
        }

        [Test]
        public void WithNoAimMissTheLooseToleranceAloneApplies()
        {
            DirectorSettings s = Settings();
            s.AlignRadians = 1.0e-3;
            s.AimMissLy = 0.0;
            double dist;
            double error = AimErrorAtLockIn(s, new Vec3(0.3, 0.2, -1.0), out dist);
            Assert.That(error, Is.LessThanOrEqualTo(1.0e-3 * 1.0001));
            Assert.That(error, Is.GreaterThan(1.0e-6), "it should not have kept turning once inside the tolerance");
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

        // The game's settings for a trip to a star: stop 1 AU away, and aim to miss by no more than 500 km.
        private static DirectorSettings LongTripToAStar()
        {
            DirectorSettings s = Settings();
            s.StandoffLy = Units.AuInLightYears;
            s.AimMissLy = 500.0 * 1000.0 / Units.MetersPerLightYear;
            return s;
        }

        /// <summary>Flies from rest until the first brake burn is over, and returns where that left the ship, measured from the target.</summary>
        private static Vec3 OffsetAfterFirstLeg(DirectorSettings s, Vec3 targetPosition)
        {
            var ship = new ShipState(Vec3.Zero, 0.0);
            var target = new Star(1, targetPosition, Vec3.Zero, 0f, 0.65f, false, false, null);
            var director = new FlightDirector(s);
            director.Begin(ship, target);
            double frame = 1.0 / 60.0 / Units.SecondsPerYear;
            bool braked = false;
            for (int guard = 0; guard < 400000 && !director.Finished; guard++)
            {
                if (director.Phase == DirectorPhase.BrakeBurn) braked = true;
                else if (braked) break;   // the brake is over, so this is where the first leg ended
                double dTau = director.NeedsRealTime ? frame : (director.PhaseYearsLeft > 0.0 ? director.PhaseYearsLeft : frame);
                director.Advance(ship, target, dTau);
            }
            Assert.That(braked, Is.True);
            return ship.Position - targetPosition;
        }

        [Test]
        public void ALongTripBrakesToTheMarkOnTheFirstLeg()
        {
            // The brake was sized from the speed, which at a gamma of about 900 is wrong by 4e-5 in rapidity: a 300 light-year
            // trip ended its first leg 0.008 ly past the mark and needed a whole second trip to correct. It should land on the mark.
            Assert.That(OffsetAfterFirstLeg(LongTripToAStar(), new Vec3(0.0, 0.0, -300.0)).Length, Is.LessThan(0.001));
        }

        [Test]
        public void AVeryLongTripStaysOnLineWithTheTarget()
        {
            // The aim used to stop at 1e-7 radians, which is about 6 AU off line after 1,000 light-years: outside the arrival
            // distance of a star, so the ship needed a second trip. Only the sideways part is checked, because that is what the aim decides.
            Vec3 line = new Vec3(0.3, 0.2, -1.0).Normalized();
            Vec3 offset = OffsetAfterFirstLeg(LongTripToAStar(), line * 1000.0);
            Vec3 sideways = offset - line * offset.Dot(line);
            Assert.That(sideways.Length, Is.LessThan(0.2 * Units.AuInLightYears));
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
