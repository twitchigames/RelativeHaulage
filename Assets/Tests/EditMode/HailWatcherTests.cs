using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class HailWatcherTests
    {
        private const int Sol = 0;
        private const double AuLy = Units.AuInLightYears;
        private const double Day = 1.0 / HailWatcher.DaysPerYear;

        // Station 0 sits 1 AU from Sol and was there from the start. Station 1 is at the same place but is founded in year 50.
        private static StationCatalogue Stations()
        {
            var list = new List<Station>
            {
                new Station("Home", Sol, new Vec3(AuLy, 0.0, 0.0)),
                new Station("Late", Sol, new Vec3(AuLy, 0.0, 0.0), 50.0),
            };
            return new StationCatalogue(StationTests.SampleStars(false), list);
        }

        private static readonly Vec3 HomeAt = new Vec3(AuLy, 0.0, 0.0);

        private static ShipState ShipAt(double offsetLy, double years, double speedTowardHome = 0.0)
        {
            // The ship sits out along +x from the station; a positive speed moves it toward the station (along -x).
            return new ShipState(HomeAt + new Vec3(offsetLy, 0.0, 0.0), years, new Vec3(-speedTowardHome, 0.0, 0.0));
        }

        private static HailCatalog Catalog(params string[] texts)
        {
            var files = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < texts.Length; i++) files.Add(new KeyValuePair<string, string>("Hails/h" + i + ".txt", "id: h" + i + "\n" + texts[i]));
            return HailCatalog.Load(files);
        }

        private const string Hello = "trigger: in-range\nrange: 0.01 ly\ntext: hello\n";

        [Test]
        public void AnInRangeHailArrivesAfterBothLightDelays()
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello), log);
            StationCatalogue st = Stations();

            // The ship is already 0.005 ly from the station at year 10. The station sees that at 10.005 and its hail needs another 0.005.
            w.Update(ShipAt(0.005, 10.0), st);
            Assert.That(w.Pending, Is.EqualTo(1));
            w.Update(ShipAt(0.005, 10.0099), st);
            Assert.That(log.Count, Is.EqualTo(0));
            w.Update(ShipAt(0.005, 10.0101), st);
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(log[0].SentAt, Is.EqualTo(10.005).Within(1e-9));
            Assert.That(log[0].Text, Is.EqualTo("hello"));
            Assert.That(log[0].Category, Is.EqualTo(HailWatcher.Category));
            Assert.That(log[0].SenderName, Is.EqualTo("Station 0"));
            Assert.That(log[0].Unread, Is.True);
        }

        [TestCase(109.9, 0)]
        [TestCase(110.0, 2)]
        [TestCase(149.9, 2)]
        [TestCase(150.1, 0)]
        public void AHailForCertainYearsIsSentOnlyThen(double years, int hails)   // both stations are there by then, and both send it
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello + "match: years 110-150\n"), log);
            w.Update(ShipAt(0.0001, years), Stations());
            Assert.That(log.Count + w.Pending, Is.EqualTo(hails));
        }

        [TestCase(109.990, 0)]
        [TestCase(109.995, 2)]   // the ship is there before the year begins, but its light arrives after that
        public void TheYearOfAHailIsTheOneInWhichTheStationSeesTheShip(double years, int hails)
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello + "match: years 110-150\n"), log);
            w.Update(ShipAt(0.005, years), Stations());
            Assert.That(log.Count + w.Pending, Is.EqualTo(hails));
        }

        [TestCase(109.5, 0)]
        [TestCase(120.0, 2)]
        [TestCase(150.5, 0)]
        public void ABeaconForCertainYearsIsHeardOnlyThen(double years, int hails)
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog("trigger: repeat\nevery-days: 10\nrange: 0.01 ly\ntext: beep\nmatch: years 110-150\n"), log);
            w.Update(ShipAt(0.0001, years), Stations());
            Assert.That(log.Count + w.Pending, Is.EqualTo(hails));
        }

        [Test]
        public void AFastShipCannotSlipThroughARangeBetweenTwoUpdates()
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello), log);
            StationCatalogue st = Stations();
            w.Update(ShipAt(1.0, 0.0), st);
            w.Update(ShipAt(-1.0, 2.5), st);   // straight through the station in one step
            Assert.That(log.Count + w.Pending, Is.EqualTo(1));
            Assert.That(log.Count, Is.EqualTo(1));   // the hail, sent at about year 1.25, has already caught the ship 1 ly past the station
        }

        [Test]
        public void AHailIsSentOncePerApproach()
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello), log);
            StationCatalogue st = Stations();
            for (int i = 0; i < 5; i++) w.Update(ShipAt(0.005, 10.0 + i), st);
            Assert.That(log.Count, Is.EqualTo(1));

            w.Update(ShipAt(0.05, 20.0), st);    // well clear of the range
            w.Update(ShipAt(0.005, 30.0), st);   // back again
            w.Update(ShipAt(0.005, 31.0), st);
            Assert.That(log.Count, Is.EqualTo(2));
        }

        [Test]
        public void ACooldownHoldsBackTheNextApproach()
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello + "cooldown-days: 100\n"), log);
            StationCatalogue st = Stations();
            w.Update(ShipAt(0.005, 10.0), st);
            w.Update(ShipAt(0.05, 10.0 + 10 * Day), st);
            w.Update(ShipAt(0.005, 10.0 + 20 * Day), st);    // back within 100 days
            w.Update(ShipAt(0.005, 10.0 + 30 * Day), st);
            Assert.That(log.Count + w.Pending, Is.EqualTo(1));

            w.Update(ShipAt(0.05, 11.0), st);
            w.Update(ShipAt(0.005, 11.5), st);               // back after the cooldown
            w.Update(ShipAt(0.005, 12.0), st);
            Assert.That(log.Count, Is.EqualTo(2));
        }

        [Test]
        public void AStationNotYetFoundedSendsNothing()
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(Hello + "from: station economy late\n"), log,
                new HailContext { EconomyId = s => s == 1 ? "late" : "trade" });
            StationCatalogue st = Stations();
            w.Update(ShipAt(0.005, 40.0), st);
            w.Update(ShipAt(0.005, 45.0), st);
            Assert.That(log.Count + w.Pending, Is.EqualTo(0));
            w.Update(ShipAt(0.05, 55.0), st);
            w.Update(ShipAt(0.005, 60.0), st);
            w.Update(ShipAt(0.005, 61.0), st);
            Assert.That(log.Count, Is.EqualTo(1));
        }

        [Test]
        public void StandingMatchesSplitTheScaleAtTenPerCent()
        {
            string hostile = Hello + "match: standing below 10%\n";
            foreach (double standing in new[] { 5.0, 10.0, 10.5, 50.0 })
            {
                var log = new MessageLog();
                var w = new HailWatcher(Catalog(hostile), log, new HailContext { Standing = (s, t) => standing });
                w.Update(ShipAt(0.005, 10.0), Stations());
                Assert.That(w.Pending, Is.EqualTo(standing <= 10.0 ? 1 : 0), "standing " + standing);
            }
        }

        [Test]
        public void ASpeedMatchUsesTheClosingSpeed()
        {
            string fast = Hello + "match: speed above 1000 km/s\n";
            var log = new MessageLog();
            var w = new HailWatcher(Catalog(fast), log);
            w.Update(ShipAt(0.005, 10.0), Stations());
            Assert.That(w.Pending, Is.EqualTo(0));            // at rest

            var w2 = new HailWatcher(Catalog(fast), new MessageLog());
            w2.Update(ShipAt(0.005, 10.0, 0.01), Stations()); // about 3,000 km/s toward the station
            Assert.That(w2.Pending, Is.EqualTo(1));

            var w3 = new HailWatcher(Catalog(fast), new MessageLog());
            w3.Update(ShipAt(0.005, 10.0, -0.01), Stations()); // as fast, but going away
            Assert.That(w3.Pending, Is.EqualTo(0));
        }

        [Test]
        public void TheFromLinePicksWhichStationsSend()
        {
            var ctx = new HailContext { EconomyId = s => "farm", StarName = s => "Sol" };
            var w = new HailWatcher(Catalog(Hello + "from: station economy trade\n"), new MessageLog(), ctx);
            w.Update(ShipAt(0.005, 10.0), Stations());
            Assert.That(w.Pending, Is.EqualTo(0));

            var w2 = new HailWatcher(Catalog(Hello + "from: station star sol economy farm\n"), new MessageLog(), ctx);
            w2.Update(ShipAt(0.005, 10.0), Stations());
            Assert.That(w2.Pending, Is.EqualTo(1));
        }

        [Test]
        public void ABeaconIsAHailOnlyTheFirstTime_ThenUpdatesSilently()
        {
            var log = new MessageLog();
            var w = new HailWatcher(Catalog("kind: beacon\ntrigger: repeat\nevery-days: 1\nrange: 0.01 ly\ntext: beacon\n"), log);
            StationCatalogue st = Stations();
            w.Update(ShipAt(0.001, 10.0), st);
            Assert.That(log.Count, Is.EqualTo(1));            // the latest send that has reached the ship, at once
            Assert.That(log[0].Kind, Is.EqualTo("beacon"));
            Assert.That(log[0].Unread, Is.True);
            double firstSent = log[0].SentAt;
            log.MarkAllRead();

            w.Update(ShipAt(0.001, 10.0 + 0.2 * Day), st);
            Assert.That(log[0].SentAt, Is.EqualTo(firstSent));   // nothing new yet
            int v = log.Version;
            w.Update(ShipAt(0.001, 10.0 + 1.5 * Day), st);
            Assert.That(log.Count, Is.EqualTo(1));            // still one message: the next send only updates it
            Assert.That(log[0].SentAt, Is.GreaterThan(firstSent));
            Assert.That(log[0].Unread, Is.False);             // and does not ask to be read again
            Assert.That(log.Version, Is.GreaterThan(v));       // but views know to redraw
            w.Update(ShipAt(0.001, 11.0), st);                // a year at high time rate: still one message
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(log.UnreadCount(), Is.EqualTo(0));
        }

        [Test]
        public void OneStationSendsOneHailOfAKindAtATime()
        {
            var w = new HailWatcher(Catalog(Hello + "kind: advert\n", Hello + "kind: advert\n", Hello + "kind: warning\n"), new MessageLog());
            w.Update(ShipAt(0.005, 10.0), Stations());
            Assert.That(w.Pending, Is.EqualTo(2));            // one advert, one warning
            w.Update(ShipAt(0.005, 10.5), Stations());
            Assert.That(w.Pending, Is.EqualTo(0));            // and the other advert does not follow later
        }

        [Test]
        public void PlaceholdersAreFilledFromTheWorld()
        {
            var ctx = new HailContext
            {
                StationName = s => "Home",
                StarName = s => "Sol",
                FactionName = (s, t) => "Federation Earth",
                AddressTerm = (s, t, seed) => "friend",
                StandoffKm = 9900.0
            };
            var log = new MessageLog();
            var w = new HailWatcher(Catalog("trigger: in-range\nrange: 0.01 ly\ntext: {from} in {star} for {faction}: hold at {standoff}, {you}.\n"), log, ctx);
            w.Update(ShipAt(0.005, 10.0), Stations());
            w.Update(ShipAt(0.005, 11.0), Stations());
            Assert.That(log[0].Text, Is.EqualTo("Home in Sol for Federation Earth: hold at " + DistanceFormat.FromKm(9900.0) + ", friend."));
            Assert.That(log[0].SenderName, Is.EqualTo("Home"));
        }

        [Test]
        public void FirstWithinFindsWhereAPathEntersARange()
        {
            double u;
            Assert.That(HailWatcher.FirstWithin(new Vec3(-2, 0, 0), new Vec3(2, 0, 0), Vec3.Zero, 1.0, out u), Is.True);
            Assert.That(u, Is.EqualTo(0.25).Within(1e-12));
            Assert.That(HailWatcher.FirstWithin(new Vec3(-2, 5, 0), new Vec3(2, 5, 0), Vec3.Zero, 1.0, out u), Is.False);
            Assert.That(HailWatcher.FirstWithin(new Vec3(0.5, 0, 0), new Vec3(3, 0, 0), Vec3.Zero, 1.0, out u), Is.True);
            Assert.That(u, Is.EqualTo(0.0));
            Assert.That(HailWatcher.FirstWithin(new Vec3(-5, 0, 0), new Vec3(-3, 0, 0), Vec3.Zero, 1.0, out u), Is.False);
        }
    }

    public class MessageLogTests
    {
        [Test]
        public void KeepsTheNewestFirstAndCountsUnread()
        {
            var log = new MessageLog(3);
            for (int i = 0; i < 5; i++) log.Add(new Message { Category = "hail", Text = "m" + i });
            Assert.That(log.Count, Is.EqualTo(3));
            Assert.That(log[0].Text, Is.EqualTo("m4"));
            Assert.That(log.UnreadCount("hail"), Is.EqualTo(3));
            Assert.That(log.UnreadCount("news"), Is.EqualTo(0));
            int v = log.Version;
            log.MarkAllRead("hail");
            Assert.That(log.UnreadCount(), Is.EqualTo(0));
            Assert.That(log.Version, Is.GreaterThan(v));
        }
    }

    public class AddressTermsTests
    {
        private static AddressTerms Terms()
        {
            var problems = new List<string>();
            ContactFile c = ContactFile.Parse("id: default\nband: 0% raider\nband: 50% captain\nband: 100% friend of {faction}\nband: oops\n",
                                              "Factions/default.txt", problems);
            AddressTerms t = AddressTerms.Parse(c, problems);
            Assert.That(problems.Count, Is.EqualTo(1));
            return t;
        }

        [Test]
        public void PicksTheHighestBandAtOrBelowTheStanding()
        {
            AddressTerms t = Terms();
            Assert.That(t.BandCount, Is.EqualTo(3));
            Assert.That(t.For(5.0, 1u, "X"), Is.EqualTo("raider"));
            Assert.That(t.For(50.0, 1u, "X"), Is.EqualTo("captain"));
            Assert.That(t.For(99.0, 1u, "X"), Is.EqualTo("captain"));
            Assert.That(t.For(150.0, 1u, "Federation Earth"), Is.EqualTo("friend of Federation Earth"));
        }

        [Test]
        public void WithNoBandsEveryoneIsCaptain()
        {
            Assert.That(new AddressTerms().For(120.0, 7u, "X"), Is.EqualTo(AddressTerms.FallbackTerm));
        }
    }
}

namespace RelativisticTrader.Core.Tests
{
    public class PingNoticesTests
    {
        private static StationCatalogue Stations()
        {
            return new StationCatalogue(StationTests.SampleStars(false), new System.Collections.Generic.List<Station>
            {
                new Station("Home", 0, new Vec3(Units.AuInLightYears, 0.0, 0.0)),
                new Station("Other", 0, new Vec3(2.0 * Units.AuInLightYears, 0.0, 0.0)),
            });
        }

        [Test]
        public void TheFirstPriceFromAListedStationGetsAMessage_LaterOnesAreSilent()
        {
            var log = new MessageLog();
            var notices = new PingNotices(log) { StationName = i => i == 0 ? "Home" : "Other" };
            StationCatalogue st = Stations();
            var known = new[] { 0 };
            Vec3 far = new Vec3(Units.AuInLightYears + 0.5, 0.0, 0.0);   // half a light-year from both stations

            notices.Update(new ShipState(far, 0.4), st, known);   // the first ping, sent at year 0, is still on its way
            Assert.That(log.Count, Is.EqualTo(0));
            notices.Update(new ShipState(far, 0.6), st, known);
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(log[0].Kind, Is.EqualTo(PingNotices.Kind));
            Assert.That(log[0].Category, Is.EqualTo(HailWatcher.Category));
            Assert.That(log[0].SenderName, Is.EqualTo("Home"));
            Assert.That(log[0].Station, Is.EqualTo(0));

            notices.Update(new ShipState(far, 3.0), st, known);   // many more pings since: no more messages
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(notices.Announced(1), Is.False);           // a station not on the list is never announced
        }
    }
}
