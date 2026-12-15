using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>What the player asks a station for.</summary>
    public enum CommsKind { StationInfo, Prices, DockingPermission, Trade }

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

        public bool Answered { get; internal set; }

        /// <summary>Galaxy time at which the ship noticed the reply had arrived. Only set once it has.</summary>
        public double AnsweredAt { get; internal set; }

        internal CommsRequest(int id, CommsKind kind, int station, double sentAt, double receivedAt, Vec3 replyOrigin, double charge)
        {
            Id = id; Kind = kind; Station = station; SentAt = sentAt; ReceivedAt = receivedAt; ReplyOrigin = replyOrigin; Charge = charge;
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
            request = null;
            double charge = ChargeFor(kind);
            if (!hold.TryCharge(charge, out reason)) return false;

            Vec3 origin;
            double heard = CommsTiming.ArrivalAtBody(ship.Position, ship.Time, stationBody, out origin);
            request = new CommsRequest(_nextId++, kind, station, ship.Time, heard, origin, charge);
            _requests.Add(request);
            return true;
        }

        /// <summary>
        /// The requests whose replies have reached the ship since the last call, oldest first. Each is returned once.
        /// </summary>
        public List<CommsRequest> CollectReplies(ShipState ship)
        {
            var arrived = new List<CommsRequest>();
            for (int i = 0; i < _requests.Count; i++)
            {
                CommsRequest r = _requests[i];
                if (r.Answered) continue;
                if (!CommsTiming.ReplyHasReached(ship, r.ReplyOrigin, r.ReceivedAt)) continue;
                r.Answered = true;
                r.AnsweredAt = ship.Time;
                arrived.Add(r);
            }
            return arrived;
        }
    }
}
