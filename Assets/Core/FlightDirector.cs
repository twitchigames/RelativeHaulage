using System;

namespace RelativisticTrader.Core
{
    public struct DirectorSettings
    {
        /// <summary>Proper acceleration at full throttle, in ly/yr^2.</summary>
        public double FullAcceleration;
        /// <summary>The throttle (0 to 1) used for the long burns.</summary>
        public double Throttle;
        /// <summary>The autopilot aims to come to rest this far from the target, in light-years.</summary>
        public double StandoffLy;
        /// <summary>
        /// The ship counts as arrived, once at rest, when it is within this many light-years of the target. Zero means 1.5 times the
        /// standoff. Set it for a station to the distance trading works from, so the autopilot never calls it arrived outside that.
        /// </summary>
        public double ArrivalLy;
        /// <summary>Counts as at rest relative to the target below this speed, as a fraction of c.</summary>
        public double StopSpeed;
        /// <summary>Before the main leg, a ship moving slower than this (fraction of c) is not stopped first. Zero means use StopSpeed.</summary>
        public double OpeningStopSpeed;
        /// <summary>Fastest turn, in radians per second of ship time.</summary>
        public double TurnRadiansPerSecond;
        /// <summary>The turn rate eases to this multiple of the angle left, per second.</summary>
        public double TurnGain;
        /// <summary>A turn is finished, and the burn locked in, when the nose is this close to the wanted direction (radians).</summary>
        public double AlignRadians;
        /// <summary>
        /// How far the ship may miss its mark sideways because of a turn that is not quite on line, in light-years. When above zero the
        /// turn before a burn is finished when the nose is within this divided by the distance, but never looser than AlignRadians
        /// and never tighter than MinAlignRadians. An angle error costs distance times angle, so a long trip needs a finer aim.
        /// Zero means AlignRadians alone.
        /// </summary>
        public double AimMissLy;
        /// <summary>The finest aim asked for, in radians, so a very long trip does not chase an angle beyond what the numbers can hold. Zero means 1e-7.</summary>
        public double MinAlignRadians;
        /// <summary>The speed limit as a Lorentz factor.</summary>
        public double MaxGamma;
        /// <summary>The shortest burn the director will plan for a small correction, in seconds of ship time.</summary>
        public double MinBurnSeconds;
        /// <summary>A turn that has not settled within this many seconds is accepted as it is, so it can never hang the flight.</summary>
        public double MaxTurnSeconds;
    }

    public enum DirectorPhase { StopTurn, StopBurn, AimTurn, AccelBurn, Cruise, FlipTurn, BrakeBurn, FaceTurn, Done, Failed }

    /// <summary>
    /// A go-to autopilot made of a few plain steps, each of which either turns the ship or holds a locked-in burn:
    ///
    ///   1. Stop: cancel any motion relative to the target (turn, then burn).
    ///   2. Aim: turn to face the target.
    ///   3. Burn towards it, for the time that puts the flip and the brake burn at the right place.
    ///   4. Cruise, only if the speed limit stops the burn from reaching halfway.
    ///   5. Flip: turn round, drive off.
    ///   6. Brake: the throttle is set from where the ship really is, so that it stops at the mark.
    ///   7. Trim: if the ship is not at rest at the mark, go round again. The error shrinks a lot each time.
    ///   8. Face: once the ship is at rest, turn to look at the target. That is the last thing the autopilot does.
    ///
    /// Begun with stopOnly, it does just step 1 (and the trim legs if some speed is left) and finishes where it stands: it is
    /// what the brake-to-target key uses.
    ///
    /// Turns need the player's eye, so the game plays them in real time. Burns and cruises are locked in and can be
    /// played at any time rate. The director only says which kind each phase is, and steps the ship as it is told.
    /// </summary>
    public sealed class FlightDirector
    {
        private const int MaxEvaluations = 30;

        private readonly DirectorSettings _s;
        private int _evaluations;
        private bool _opened;   // the main leg has started, so the strict stop speed applies from here on
        private bool _stopOnly; // only cancel the motion relative to the target: no trip, no turn to face it afterwards

        public DirectorPhase Phase { get; private set; }
        /// <summary>Throttle in use right now, 0 to 1 of full.</summary>
        public double Throttle { get; private set; }
        /// <summary>Ship time left in a burn or cruise, in years.</summary>
        public double PhaseYearsLeft { get; private set; }
        /// <summary>A message for the player, set when a flight is locked in. The game reads it and clears it.</summary>
        public string Announcement { get; set; }
        public string FailureReason { get; private set; }

        /// <summary>The galaxy time at which the ship is expected to arrive.</summary>
        public double EtaGalaxyTime { get; private set; }
        /// <summary>The ship's own clock at which it is expected to arrive.</summary>
        public double EtaProperTime { get; private set; }

        public bool Finished { get { return Phase == DirectorPhase.Done || Phase == DirectorPhase.Failed; } }

        /// <summary>True for the phases where the ship turns, which the game plays in real time.</summary>
        public bool NeedsRealTime
        {
            get { return Phase == DirectorPhase.StopTurn || Phase == DirectorPhase.AimTurn || Phase == DirectorPhase.FlipTurn || Phase == DirectorPhase.FaceTurn; }
        }

        private double _cruiseYears;
        private double _turnSeconds;

        public FlightDirector(DirectorSettings settings) { _s = settings; }

        /// <summary>
        /// Start a flight. With stopOnly the director only stops the ship relative to the target (turn, burn, and trim legs
        /// if some speed is left) and finishes there, wherever the ship is. It does not fly to the target or turn to face it.
        /// </summary>
        public void Begin(ShipState ship, Star target, bool stopOnly = false)
        {
            _evaluations = 0;
            _opened = false;
            _stopOnly = stopOnly;
            Announcement = null;
            FailureReason = null;
            Evaluate(ship, target);
            Preview(ship, target);
        }

        /// <summary>
        /// Move the ship on by up to dTau years of ship time. Returns how much was used, which is less than dTau when a
        /// burn ends partway through. Zero means the phase changed and nothing was flown this call.
        /// </summary>
        public double Advance(ShipState ship, Star target, double dTau)
        {
            switch (Phase)
            {
                case DirectorPhase.StopTurn:
                case DirectorPhase.AimTurn:
                case DirectorPhase.FlipTurn:
                case DirectorPhase.FaceTurn:
                    return AdvanceTurn(ship, target, dTau);
                case DirectorPhase.StopBurn:
                case DirectorPhase.AccelBurn:
                case DirectorPhase.Cruise:
                case DirectorPhase.BrakeBurn:
                    return AdvanceBurn(ship, target, dTau);
                default:
                    return 0.0;
            }
        }

        // ---------------- deciding what comes next ----------------

        private void Evaluate(ShipState ship, Star target)
        {
            Throttle = 0.0;
            double dist = Targeting.Distance(ship, target);
            double rel = Targeting.RelativeSpeed(ship, Targeting.FourVelocity(target.Velocity));

            if (_stopOnly)
            {
                if (rel < _s.StopSpeed) { Phase = DirectorPhase.Done; return; }
                if (++_evaluations > MaxEvaluations)
                {
                    Phase = DirectorPhase.Failed;
                    FailureReason = "Not quite at rest after several trims.";
                    return;
                }
                Phase = DirectorPhase.StopTurn;
                return;
            }

            double arrival = _s.ArrivalLy > 0.0 ? _s.ArrivalLy : 1.5 * _s.StandoffLy;
            if (dist <= arrival && rel < _s.StopSpeed)
            {
                // At rest at the mark. The last thing to do is turn and look at the target, if the nose is not already on it.
                Vec3 look;
                bool facing = true;
                if (Targeting.DirectionInShip(ship, target, out look))
                    facing = Math.Acos(Math.Max(-1.0, Math.Min(1.0, -look.Z))) <= _s.AlignRadians;
                _turnSeconds = 0.0;
                Phase = facing ? DirectorPhase.Done : DirectorPhase.FaceTurn;
                return;
            }
            if (++_evaluations > MaxEvaluations)
            {
                Phase = DirectorPhase.Failed;
                FailureReason = "Not quite at rest after several trims.";
                return;
            }
            // A little leftover speed does not matter at the start of a long trip, and the trim legs at the end deal with it.
            double stopLimit = (!_opened && dist > 3.0 * _s.StandoffLy) ? Math.Max(_s.StopSpeed, _s.OpeningStopSpeed) : _s.StopSpeed;
            Phase = rel >= stopLimit ? DirectorPhase.StopTurn : DirectorPhase.AimTurn;
        }

        // A rough look at the whole trip, so the player sees an arrival time before the flight is locked in.
        private void Preview(ShipState ship, Star target)
        {
            if (Finished || _stopOnly) { EtaGalaxyTime = ship.Time; EtaProperTime = ship.ProperTime; return; }
            double d = Math.Max(Targeting.Distance(ship, target) - _s.StandoffLy, 0.0);
            double a = _s.Throttle * _s.FullAcceleration;
            Transfer.Leg leg = Transfer.Plan(d, a, FlipYears(d), _s.MaxGamma);
            EtaGalaxyTime = ship.Time + leg.TotalGalaxyYears;
            EtaProperTime = ship.ProperTime + leg.TotalShipYears;
        }

        // How close to line the nose must be before a burn is locked in, for a burn over this distance.
        private double AimTolerance(double distanceLy)
        {
            if (_s.AimMissLy <= 0.0) return _s.AlignRadians;
            double floor = _s.MinAlignRadians > 0.0 ? _s.MinAlignRadians : 1e-7;
            double wanted = _s.AimMissLy / Math.Max(distanceLy, 1e-30);
            return Math.Max(Math.Min(_s.AlignRadians, wanted), Math.Min(floor, _s.AlignRadians));
        }

        // The tolerance for the turn that is under way. Stopping and facing the target are not aimed at a distant mark, so they keep the loose one.
        private double TurnTolerance(ShipState ship, Star target)
        {
            if (Phase == DirectorPhase.StopTurn || Phase == DirectorPhase.FaceTurn) return _s.AlignRadians;
            return AimTolerance(Targeting.Distance(ship, target));
        }

        private double FlipYears(double distanceLy)
        {
            return Transfer.FlipYears(_s.TurnRadiansPerSecond, _s.TurnGain, AimTolerance(distanceLy));
        }

        /// <summary>How far off line the nose was, in radians, when the last turn ended. For diagnosis.</summary>
        public double LastAimError { get; private set; }
        /// <summary>The tolerance that turn was held to, in radians. For diagnosis.</summary>
        public double LastAimTolerance { get; private set; }

        // ---------------- turning ----------------

        private bool Want(ShipState ship, Star target, out Vec3 want)
        {
            want = Vec3.Zero;
            if (Phase == DirectorPhase.AimTurn || Phase == DirectorPhase.FaceTurn) return Targeting.DirectionInShip(ship, target, out want);

            // The thrust direction that cuts the speed relative to the target: toward where the target seems to be moving.
            Vec3 gm = ship.ToShipFrame(Targeting.FourVelocity(target.Velocity)).Space;
            double len = gm.Length;
            if (len < 1e-12) return false;
            want = gm * (1.0 / len);
            return true;
        }

        private double AdvanceTurn(ShipState ship, Star target, double dTau)
        {
            Throttle = 0.0;
            _turnSeconds += dTau * Units.SecondsPerYear;
            Vec3 want;
            if (!Want(ship, target, out want) || _turnSeconds > _s.MaxTurnSeconds) { OnAligned(ship, target); return 0.0; }

            // The angle from the nose (0, 0, -1) to the wanted direction. atan2 stays accurate for the very small angles a long trip needs.
            double angle = Math.Atan2(Math.Sqrt(want.X * want.X + want.Y * want.Y), -want.Z);
            double tolerance = TurnTolerance(ship, target);
            if (angle <= tolerance)
            {
                LastAimError = angle;
                LastAimTolerance = tolerance;
                OnAligned(ship, target);
                return 0.0;
            }

            double seconds = dTau * Units.SecondsPerYear;
            double rate = Math.Min(_s.TurnRadiansPerSecond, _s.TurnGain * angle);
            if (seconds > 0.0) rate = Math.Min(rate, angle / seconds);   // never turn past the mark in one step

            Vec3 axis = new Vec3(want.Y, -want.X, 0.0);
            double al = axis.Length;
            axis = al < 1e-9 ? new Vec3(0.0, 1.0, 0.0) : axis / al;

            ship.Step(Vec3.Zero, axis * (rate * Units.SecondsPerYear), dTau);
            return dTau;
        }

        private void OnAligned(ShipState ship, Star target)
        {
            if (Phase == DirectorPhase.FaceTurn) { _turnSeconds = 0.0; Phase = DirectorPhase.Done; return; }
            double a = _s.Throttle * _s.FullAcceleration;
            double dist = Targeting.Distance(ship, target);
            double rel = Targeting.RelativeSpeed(ship, Targeting.FourVelocity(target.Velocity));
            double phi = Transfer.Rapidity(rel);
            _turnSeconds = 0.0;

            if (Phase == DirectorPhase.StopTurn)
            {
                double minYears = _s.MinBurnSeconds / Units.SecondsPerYear;
                double throttle = Math.Min(_s.Throttle, phi / (_s.FullAcceleration * minYears));
                throttle = Math.Max(throttle, 1e-6);
                PhaseYearsLeft = phi / (throttle * _s.FullAcceleration);
                Throttle = throttle;
                Phase = DirectorPhase.StopBurn;
                Announcement = "Flight locked in: stopping relative to target. Burn " + Duration(PhaseYearsLeft) + ".";
                return;
            }

            if (Phase == DirectorPhase.AimTurn)
            {
                double d = Math.Max(dist - _s.StandoffLy, 0.0);
                Transfer.Leg leg = Transfer.Plan(d, a, FlipYears(d), _s.MaxGamma);
                Throttle = _s.Throttle;
                PhaseYearsLeft = leg.BurnYears;
                _cruiseYears = leg.CruiseYears;
                EtaGalaxyTime = ship.Time + leg.TotalGalaxyYears;
                EtaProperTime = ship.ProperTime + leg.TotalShipYears;
                Phase = DirectorPhase.AccelBurn;
                _opened = true;
                Announcement = "Flight locked in: burning for " + Duration(leg.BurnYears) + ", reaching a max gamma of "
                             + leg.PeakGamma.ToString(leg.PeakGamma < 100.0 ? "F1" : "F0") + ".";
                return;
            }

            // The flip is done. Set the brake throttle from where the ship really is, so that it stops at the mark.
            if (phi < 1e-12) { Evaluate(ship, target); return; }   // nothing left to brake away
            double remaining = dist - _s.StandoffLy;
            double need;
            bool late = false;
            if (remaining <= 0.0) { need = _s.FullAcceleration; late = true; }
            else
            {
                need = Transfer.StoppingDistance(phi, 1.0) / remaining;   // acceleration that stops exactly at the mark
                if (need > _s.FullAcceleration) { need = _s.FullAcceleration; late = true; }
            }
            double brakeThrottle = Math.Max(need / _s.FullAcceleration, 1e-6);
            Throttle = brakeThrottle;
            PhaseYearsLeft = phi / need;
            Phase = DirectorPhase.BrakeBurn;
            EtaGalaxyTime = ship.Time + Math.Sinh(phi) / need;
            EtaProperTime = ship.ProperTime + PhaseYearsLeft;
            Announcement = "Flight locked in: braking for " + Duration(PhaseYearsLeft)
                         + (late ? ". Flip was late, so expect to overshoot and trim." : ".");
        }

        // ---------------- locked-in burns ----------------

        private double AdvanceBurn(ShipState ship, Star target, double dTau)
        {
            double use = Math.Min(dTau, PhaseYearsLeft);
            if (use > 0.0)
            {
                double thrust = Phase == DirectorPhase.Cruise ? 0.0 : Throttle * _s.FullAcceleration;
                ship.Step(new Vec3(0.0, 0.0, -thrust), Vec3.Zero, use);
                PhaseYearsLeft -= use;
            }

            if (PhaseYearsLeft <= 1e-13)
            {
                PhaseYearsLeft = 0.0;
                switch (Phase)
                {
                    case DirectorPhase.AccelBurn:
                        if (_cruiseYears > 0.0)
                        {
                            Phase = DirectorPhase.Cruise;
                            Throttle = 0.0;
                            PhaseYearsLeft = _cruiseYears;
                        }
                        else { Phase = DirectorPhase.FlipTurn; Throttle = 0.0; }
                        break;
                    case DirectorPhase.Cruise:
                        Phase = DirectorPhase.FlipTurn;
                        Throttle = 0.0;
                        break;
                    default:   // a stop or the brake: look at where we are
                        Evaluate(ship, target);
                        break;
                }
            }
            return use;
        }

        private static string Duration(double years)
        {
            double s = years * Units.SecondsPerYear;
            if (s < 120.0) return s.ToString("F0") + " s";
            if (s < 7200.0) return (s / 60.0).ToString("F0") + " min";
            if (s < 172800.0) return (s / 3600.0).ToString("F1") + " hours";
            if (s < 86400.0 * 400.0) return (s / 86400.0).ToString("F0") + " days";
            return years.ToString("F1") + " years";
        }
    }
}
