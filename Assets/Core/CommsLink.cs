using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>What the player asks a station for.</summary>
    public enum CommsKind { StationInfo, Prices, DockingPermission, Trade, Reply }

    /// <summary>
    /// The light-speed timing of a message to a station and its reply. No Unity types, in galaxy time and light-years,
    /// with c = 1.
    /// </summary>
    public static class CommsTiming
    {
        /// <summary>
        /// When a message sent from a place and time reaches a body that moves in a straight line, and where the body is then.
        /// Solves t = sentAt + |body(t) - from| by iteration, which converges fast because bodies are slow.
        /// </summary>
        public static double ArrivalAtBody(Vec3 from, double sentAt, Star body, out Vec3 bodyPosition)
        {
            double t = sentAt;
            Vec3 s = body.PositionAt(t);
            double dist = (s - from).Length;
            for (int i = 0; i < 40; i++)
            {
                double next = sentAt + dist;
                bool settled = Math.Abs(next - t) < 1e-12;
                t = next;
                s = body.PositionAt(t);
                dist = (s - from).Length;
                if (settled) break;
            }
            bodyPosition = s;
            return t;
        }

        /// <summary>
        /// Whether a reply sent from a place and time has reached the ship, wherever the ship has got to. The ship moves
        /// slower than light, so once the reply has caught it, it stays caught.
        /// </summary>
        public static bool ReplyHasReached(ShipState ship, Vec3 origin, double emittedAt)
        {
            return (ship.Position - origin).Length <= ship.Time - emittedAt + 1e-12;
        }
    }

    /// <summary>What a trade request asks for. A buy holds credits and a sale sets goods aside until the station answers.</summary>
    public sealed class TradeOrder
    {
        public readonly Good Good;
        public readonly int Quantity;
        public readonly bool Buying;

        /// <summary>For a buy, the most the player will pay per unit. The order fails if the station's price is higher. Not used for a sale.</summary>
        public readonly double LimitPerUnit;

        /// <summary>The credits held when the order was sent. Zero for a sale.</summary>
        public readonly double HeldCredits;

        public TradeOrder(Good good, int quantity, bool buying, double limitPerUnit, double heldCredits)
        {
            Good = good; Quantity = quantity; Buying = buying; LimitPerUnit = limitPerUnit; HeldCredits = heldCredits;
        }
    }

    /// <summary>One thing the player has asked a station for.</summary>
    public sealed class CommsRequest
    {
        public readonly int Id;
        public readonly CommsKind Kind;
        public readonly int Station;

        /// <summary>Galaxy time the request left the ship.</summary>
        public readonly double SentAt;

        /// <summary>Galaxy time the station hears it. What the station answers is as of this moment.</summary>
        public readonly double ReceivedAt;

        /// <summary>Where the station is when it hears the request, which is where the reply starts from.</summary>
        public readonly Vec3 ReplyOrigin;

        /// <summary>Credits taken when the request was sent.</summary>
        public readonly double Charge;

        /// <summary>The order, for a trade request. Null for any other kind.</summary>
        public readonly TradeOrder Order;

        /// <summary>The id of the comms line the request was sent from, so its reply can use that line's words. Empty if none.</summary>
        public string OptionId = "";

        public bool Answered { get; internal set; }

        /// <summary>Galaxy time at which the ship noticed the reply had arrived. Only set once it has.</summary>
        public double AnsweredAt { get; internal set; }

        internal CommsRequest(int id, CommsKind kind, int station, double sentAt, double receivedAt, Vec3 replyOrigin, double charge,
                              TradeOrder order = null)
        {
            Id = id; Kind = kind; Station = station; SentAt = sentAt; ReceivedAt = receivedAt; ReplyOrigin = replyOrigin; Charge = charge;
            Order = order;
        }
    }

    /// <summary>
    /// The requests the player has out. Sending one costs its charge at once, and it is answered when the station's reply,
    /// travelling back at the speed of light, reaches the ship. Nothing here stops time or the ship.
    /// </summary>
    public sealed class CommsLink
    {
        /// <summary>What it costs to ask a station for its current prices.</summary>
        public static double PricesCharge = 5.0;

        private readonly List<CommsRequest> _requests = new List<CommsRequest>();
        private int _nextId = 1;

        // The ship's clock against galaxy time, sampled as it flies. It lets a reply that arrives later find what the ship's own
        // clock read at the moment the station heard the request, which is when a trade is settled.
        private readonly List<double> _trackTime = new List<double>();
        private readonly List<double> _trackProper = new List<double>();

        /// <summary>Note the ship's clock. Called every frame by the game, and by every send and collect.</summary>
        public void Observe(ShipState ship)
        {
            int n = _trackTime.Count;
            if (n > 0 && ship.Time <= _trackTime[n - 1]) return;
            _trackTime.Add(ship.Time);
            _trackProper.Add(ship.ProperTime);
        }

        /// <summary>
        /// What the ship's own clock read at a galaxy time the ship has already passed, found between the nearest samples. Before the
        /// first sample it gives the first, and after the last it gives the last.
        /// </summary>
        public double ShipYearsAt(double galaxyTime)
        {
            int n = _trackTime.Count;
            if (n == 0) return 0.0;
            if (galaxyTime <= _trackTime[0]) return _trackProper[0];
            if (galaxyTime >= _trackTime[n - 1]) return _trackProper[n - 1];
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_trackTime[mid] <= galaxyTime) lo = mid; else hi = mid;
            }
            double f = (galaxyTime - _trackTime[lo]) / (_trackTime[hi] - _trackTime[lo]);
            return _trackProper[lo] + f * (_trackProper[hi] - _trackProper[lo]);
        }

        // Samples from before the oldest request still waiting are no longer needed, apart from the one just before it.
        private void TrimTrack()
        {
            double oldest = double.PositiveInfinity;
            for (int i = 0; i < _requests.Count; i++)
                if (!_requests[i].Answered && _requests[i].ReceivedAt < oldest) oldest = _requests[i].ReceivedAt;
            if (double.IsPositiveInfinity(oldest)) oldest = _trackTime.Count > 0 ? _trackTime[_trackTime.Count - 1] : 0.0;
            int drop = 0;
            while (drop + 1 < _trackTime.Count && _trackTime[drop + 1] <= oldest) drop++;
            if (drop > 0) { _trackTime.RemoveRange(0, drop); _trackProper.RemoveRange(0, drop); }
        }

        /// <summary>Every request, oldest first, answered or not.</summary>
        public IList<CommsRequest> Requests { get { return _requests; } }

        /// <summary>How many are still waiting for their reply.</summary>
        public int Pending
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _requests.Count; i++) if (!_requests[i].Answered) n++;
                return n;
            }
        }

        public static double ChargeFor(CommsKind kind)
        {
            return kind == CommsKind.Prices ? PricesCharge : 0.0;
        }

        /// <summary>
        /// Send a request to a station. Refused, with nothing taken, if the ship cannot pay its charge.
        /// </summary>
        public bool TrySend(CommsKind kind, int station, Star stationBody, ShipState ship, CargoHold hold,
                            out CommsRequest request, out string reason)
        {
            return TrySend(kind, station, stationBody, ship, hold, ChargeFor(kind), "", out request, out reason);
        }

        /// <summary>Send a request from a comms line, with that line's charge. Refused, with nothing taken, if the ship cannot pay it.</summary>
        public bool TrySend(CommsKind kind, int station, Star stationBody, ShipState ship, CargoHold hold, double charge, string optionId,
                            out CommsRequest request, out string reason)
        {
            request = null;
            Observe(ship);
            if (!hold.TryCharge(charge, out reason)) return false;

            Vec3 origin;
            double heard = CommsTiming.ArrivalAtBody(ship.Position, ship.Time, stationBody, out origin);
            request = new CommsRequest(_nextId++, kind, station, ship.Time, heard, origin, charge);
            request.OptionId = optionId ?? "";
            _requests.Add(request);
            return true;
        }

        /// <summary>
        /// Send a trade order. A buy holds the most it could cost (the quantity times the limit price) and a sale sets its goods
        /// aside, both until the station answers. Refused, with nothing held, if the player cannot cover it.
        /// </summary>
        public bool TrySendTrade(int station, Star stationBody, ShipState ship, CargoHold hold, Good good, int quantity, bool buying,
                                 double limitPerUnit, out CommsRequest request, out string reason)
        {
            return TrySendTrade(station, stationBody, ship, hold, good, quantity, buying, limitPerUnit, double.PositiveInfinity, out request, out reason);
        }

        /// <summary>
        /// As above, but the ship must be within a range of the station to trade, in light-years. Asking for prices or information has
        /// no range; only a trade does, because goods and credits have to change hands.
        /// </summary>
        public bool TrySendTrade(int station, Star stationBody, ShipState ship, CargoHold hold, Good good, int quantity, bool buying,
                                 double limitPerUnit, double maxRangeLy, out CommsRequest request, out string reason)
        {
            request = null;
            reason = null;
            Observe(ship);
            double distance = (stationBody.PositionAt(ship.Time) - ship.Position).Length;
            if (distance > maxRangeLy)
            {
                reason = "Too far from the station to trade. Come within " + (maxRangeLy * Units.MetersPerLightYear / 1000.0).ToString("N0")
                         + " km; you are " + (distance * Units.MetersPerLightYear / 1000.0).ToString("N0") + " km away.";
                return false;
            }
            if (quantity <= 0) { reason = "Nothing to trade."; return false; }

            double held = 0.0;
            if (buying)
            {
                if (limitPerUnit <= 0.0) { reason = "Set a price limit."; return false; }
                if (quantity > hold.Free) { reason = "Not enough room in the hold."; return false; }
                held = quantity * limitPerUnit;
                if (!hold.TryCharge(held, out reason)) return false;
            }
            else if (!hold.TryReserve(good, quantity, ship.ProperTime, out reason)) return false;

            Vec3 origin;
            double heard = CommsTiming.ArrivalAtBody(ship.Position, ship.Time, stationBody, out origin);
            request = new CommsRequest(_nextId++, CommsKind.Trade, station, ship.Time, heard, origin, 0.0,
                                       new TradeOrder(good, quantity, buying, limitPerUnit, held));
            _requests.Add(request);
            return true;
        }

        /// <summary>
        /// The requests whose replies have reached the ship since the last call, oldest first. Each is returned once.
        /// </summary>
        public List<CommsRequest> CollectReplies(ShipState ship)
        {
            var arrived = new List<CommsRequest>();
            TrimTrack();
            Observe(ship);
            for (int i = 0; i < _requests.Count; i++)
            {
                CommsRequest r = _requests[i];
                if (r.Answered) continue;
                if (!CommsTiming.ReplyHasReached(ship, r.ReplyOrigin, r.ReceivedAt)) continue;
                r.Answered = true;
                r.AnsweredAt = ship.Time;
                arrived.Add(r);
            }
            // The clock history is kept until the caller has had time to settle these (see ShipYearsAt), so it is trimmed on the next call.
            return arrived;
        }
    }
}
