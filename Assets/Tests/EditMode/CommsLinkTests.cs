using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CommsLinkTests
    {
        private static string Reason;

        // A body of no particular colour, at a position, with a velocity.
        private static Star Body(Vec3 position, Vec3 velocity)
        {
            return new Star(0, position, velocity, 5f, 0.6f, false, false, "Body");
        }

        [Test]
        public void MessageToAStationAtRest_TakesItsDistanceInYears()
        {
            Vec3 at;
            double heard = CommsTiming.ArrivalAtBody(Vec3.Zero, 10.0, Body(new Vec3(3.0, 0.0, 0.0), Vec3.Zero), out at);
            Assert.That(heard, Is.EqualTo(13.0).Within(1e-9));
            Assert.That(at.X, Is.EqualTo(3.0).Within(1e-9));
        }

        [Test]
        public void MessageToAStationMovingAway_ChasesIt()
        {
            // The station is 1 ly away and receding at 0.1 c. The message catches it when 1 + 0.1 t = t, so at t = 1 / 0.9.
            Vec3 at;
            double heard = CommsTiming.ArrivalAtBody(Vec3.Zero, 0.0, Body(new Vec3(1.0, 0.0, 0.0), new Vec3(0.1, 0.0, 0.0)), out at);
            Assert.That(heard, Is.EqualTo(1.0 / 0.9).Within(1e-9));
            Assert.That(at.X, Is.EqualTo(heard).Within(1e-9));
        }

        [Test]
        public void ReplyToAStationAtRest_ArrivesAfterTheRoundTrip()
        {
            var link = new CommsLink();
            var hold = new CargoHold(100.0, 10);
            var ship = new ShipState(Vec3.Zero, 0.0);
            CommsRequest r;
            Assert.That(link.TrySend(CommsKind.StationInfo, 0, Body(new Vec3(1.0, 0.0, 0.0), Vec3.Zero), ship, hold, out r, out Reason), Is.True);
            Assert.That(r.ReceivedAt, Is.EqualTo(1.0).Within(1e-9));

            Assert.That(link.CollectReplies(new ShipState(Vec3.Zero, 1.99)), Is.Empty);
            Assert.That(link.Pending, Is.EqualTo(1));
            Assert.That(link.CollectReplies(new ShipState(Vec3.Zero, 2.01)).Count, Is.EqualTo(1));
            Assert.That(link.Pending, Is.EqualTo(0));
            Assert.That(r.Answered, Is.True);
        }

        [Test]
        public void ReplyMeetsAShipFlyingTowardsIt_EarlierThanTheRoundTrip()
        {
            // The station is 10 ly away and the ship leaves at 0.5 c towards it. The request is heard at t = 10 and the
            // reply, starting from x = 10, meets the ship when 10 - 0.5 T = T - 10, which is T = 13.33. At rest it would be 20.
            var link = new CommsLink();
            var hold = new CargoHold(100.0, 10);
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.5, 0.0, 0.0));
            CommsRequest r;
            link.TrySend(CommsKind.StationInfo, 0, Body(new Vec3(10.0, 0.0, 0.0), Vec3.Zero), ship, hold, out r, out Reason);
            Assert.That(r.ReceivedAt, Is.EqualTo(10.0).Within(1e-9));

            Assert.That(link.CollectReplies(new ShipState(new Vec3(0.5 * 13.3, 0.0, 0.0), 13.3, new Vec3(0.5, 0.0, 0.0))), Is.Empty);
            Assert.That(link.CollectReplies(new ShipState(new Vec3(0.5 * 13.4, 0.0, 0.0), 13.4, new Vec3(0.5, 0.0, 0.0))).Count, Is.EqualTo(1));
        }

        [Test]
        public void ARepliedRequest_IsNotReturnedAgain()
        {
            var link = new CommsLink();
            var hold = new CargoHold(100.0, 10);
            CommsRequest r;
            link.TrySend(CommsKind.DockingPermission, 0, Body(new Vec3(1.0, 0.0, 0.0), Vec3.Zero), new ShipState(Vec3.Zero, 0.0), hold, out r, out Reason);
            Assert.That(link.CollectReplies(new ShipState(Vec3.Zero, 5.0)).Count, Is.EqualTo(1));
            Assert.That(link.CollectReplies(new ShipState(Vec3.Zero, 6.0)), Is.Empty);
            Assert.That(r.AnsweredAt, Is.EqualTo(5.0).Within(1e-9));
        }

        [Test]
        public void PricesCostFiveCredits_TakenWhenSent()
        {
            var link = new CommsLink();
            var hold = new CargoHold(100.0, 10);
            CommsRequest r;
            Assert.That(link.TrySend(CommsKind.Prices, 0, Body(new Vec3(1.0, 0.0, 0.0), Vec3.Zero), new ShipState(Vec3.Zero, 0.0), hold, out r, out Reason), Is.True);
            Assert.That(hold.Credits, Is.EqualTo(95.0).Within(1e-9));
            Assert.That(r.Charge, Is.EqualTo(5.0));
        }

        [Test]
        public void ARequestThatCannotBePaidFor_IsNotSent()
        {
            var link = new CommsLink();
            var hold = new CargoHold(4.0, 10);
            CommsRequest r;
            Assert.That(link.TrySend(CommsKind.Prices, 0, Body(new Vec3(1.0, 0.0, 0.0), Vec3.Zero), new ShipState(Vec3.Zero, 0.0), hold, out r, out Reason), Is.False);
            Assert.That(r, Is.Null);
            Assert.That(hold.Credits, Is.EqualTo(4.0));
            Assert.That(link.Requests, Is.Empty);
        }

        [Test]
        public void OtherRequestsAreFree()
        {
            var link = new CommsLink();
            var hold = new CargoHold(0.0, 10);
            CommsRequest r;
            Assert.That(link.TrySend(CommsKind.StationInfo, 0, Body(new Vec3(1.0, 0.0, 0.0), Vec3.Zero), new ShipState(Vec3.Zero, 0.0), hold, out r, out Reason), Is.True);
            Assert.That(link.TrySend(CommsKind.DockingPermission, 0, Body(new Vec3(1.0, 0.0, 0.0), Vec3.Zero), new ShipState(Vec3.Zero, 0.0), hold, out r, out Reason), Is.True);
            Assert.That(hold.Credits, Is.EqualTo(0.0));
        }

        [Test]
        public void ChargeCannotBeNegative()
        {
            var hold = new CargoHold(10.0, 10);
            Assert.That(hold.TryCharge(-1.0, out Reason), Is.False);
            Assert.That(hold.TryCharge(10.0, out Reason), Is.True);
            Assert.That(hold.Credits, Is.EqualTo(0.0));
        }
    }
}
