using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class BroadcasterCatalogTests
    {
        private const string Herald =
            "id: herald\nname: The Herald\ndomain: scheduled\ndomain: after\nhome: Sol\nfounded: 0\nprice: 500\nterm-decades: 1\n" +
            "promo: Brought to you by {network}.\n";

        [Test]
        public void ReadsEveryKey()
        {
            BroadcasterCatalog cat = BroadcasterCatalog.Load(new[] { new KeyValuePair<string, string>("Broadcasters/herald.txt", Herald) });
            BroadcasterDef b = cat.Find("herald");
            Assert.That(b.Name, Is.EqualTo("The Herald"));
            Assert.That(b.Covers("scheduled"), Is.True);
            Assert.That(b.Covers("border-change"), Is.False);
            Assert.That(b.Home, Is.EqualTo("Sol"));
            Assert.That(b.Price, Is.EqualTo(500.0));
            Assert.That(b.TermDecades, Is.EqualTo(1.0));
            Assert.That(b.Promo, Is.EqualTo(new[] { "Brought to you by {network}." }));
            Assert.That(cat.Problems, Is.Empty);
        }

        [Test]
        public void NothingIsDropped_MissingValuesAreFilled()
        {
            BroadcasterCatalog cat = BroadcasterCatalog.Load(new[] { new KeyValuePair<string, string>("Broadcasters/bare.txt", "id: bare\ndomain: gossip\nparent: herald\n") });
            BroadcasterDef b = cat.Find("bare");
            Assert.That(b, Is.Not.Null);
            Assert.That(b.CoversAll, Is.True);
            Assert.That(b.Price, Is.InRange(200.0, 2000.0));
            Assert.That(b.TermDecades, Is.InRange(1.0, 3.0));
            Assert.That(b.Promo, Is.EqualTo(new[] { BroadcasterCatalog.FallbackPromo }));
            // parent not used here, name, unknown domain word, no domain left, home, price, term, promo
            Assert.That(cat.Problems.Count, Is.EqualTo(8));
        }
    }

    public class NewsCatalogTests
    {
        internal static BroadcasterCatalog Networks()
        {
            return BroadcasterCatalog.Load(new[]
            {
                new KeyValuePair<string, string>("Broadcasters/herald.txt",
                    "id: herald\nname: The Herald\ndomain: scheduled\ndomain: after\nhome: Sol\nprice: 500\nterm-decades: 1\npromo: Brought to you by {network}.\n"),
                new KeyValuePair<string, string>("Broadcasters/wire.txt",
                    "id: wire\nname: The Wire\ndomain: border-change\nhome: Sol\nprice: 100\nterm-decades: 2\npromo: Subscribe to {network}.\n"),
            });
        }

        internal static NewsCatalog Load(params string[] texts)
        {
            var files = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < texts.Length; i++)
            {
                string id = texts[i].Substring(4, texts[i].IndexOf('\n') - 4);
                files.Add(new KeyValuePair<string, string>("News/" + id + ".txt", texts[i]));
            }
            return NewsCatalog.Load(files, Networks());
        }

        private const string Lattice =
            "id: lattice\nname: Lattice done\nfrom: station star sol economy industrial\ntrigger: scheduled\nat: 20:0:0\n" +
            "match: faction founding\ndelay-days: 3-20\nimportance: big\nreach: galaxy\nnetwork: herald\n" +
            "headline: Lattice completed at {star}\nbody: As of {event-date}, the ring is done.\neffect: price food x0.8 fade-years 10\n";

        [Test]
        public void ReadsEveryKey()
        {
            NewsCatalog cat = Load(Lattice);
            NewsDef n = cat.Find("lattice");
            Assert.That(n.Trigger, Is.EqualTo(NewsTrigger.Scheduled));
            double year20;
            GameCalendar.ToYears(20, 0, 0, out year20);
            Assert.That(n.AtYears, Is.EqualTo(year20));
            Assert.That(n.From[0].Star, Is.EqualTo("sol"));
            Assert.That(n.From[0].Economy, Is.EqualTo("industrial"));
            Assert.That(n.Matches[0].Kind, Is.EqualTo(NewsMatchKind.FactionFounding));
            Assert.That(n.DelayMinDays, Is.EqualTo(3.0));
            Assert.That(n.DelayMaxDays, Is.EqualTo(20.0));
            Assert.That(n.Big, Is.True);
            Assert.That(n.SystemOnly, Is.False);
            Assert.That(n.Network, Is.EqualTo("herald"));
            Assert.That(n.Effects.Count, Is.EqualTo(1));
            Assert.That(cat.Problems, Is.Empty);
        }

        [Test]
        public void AnAfterItemNamesWhatItFollowsAndHowLongAfter()
        {
            NewsCatalog cat = Load(Lattice, "id: centenary\ntrigger: after\nafter: lattice 100 years\nnetwork: herald\nheadline: A century\n");
            NewsDef n = cat.Find("centenary");
            Assert.That(n.Trigger, Is.EqualTo(NewsTrigger.After));
            Assert.That(n.AfterId, Is.EqualTo("lattice"));
            Assert.That(n.AfterYears, Is.EqualTo(100.0));
            Assert.That(cat.Problems, Is.Empty);
        }

        [Test]
        public void NewsThatCannotBePlacedBecomesADatedStory()
        {
            NewsCatalog cat = Load(
                "id: a\nnetwork: herald\nheadline: no trigger\n",
                "id: b\ntrigger: scheduled\nat: 20:14:1\nnetwork: herald\nheadline: bad date\n",
                "id: c\ntrigger: after\nafter: nobody\nnetwork: herald\nheadline: follows nothing\n",
                "id: d\ntrigger: after\nafter: e\nnetwork: herald\nheadline: circle\n",
                "id: e\ntrigger: after\nafter: d\nnetwork: herald\nheadline: circle\n");
            foreach (string id in new[] { "a", "b", "c" })
            {
                Assert.That(cat.Find(id).Trigger, Is.EqualTo(NewsTrigger.Scheduled), id);
                Assert.That(cat.Find(id).AtYears, Is.InRange(1.0, 100.0), id);
            }
            // One of the circle is made a dated story, and the other then follows it.
            Assert.That(cat.Find("d").Trigger == NewsTrigger.Scheduled || cat.Find("e").Trigger == NewsTrigger.Scheduled, Is.True);
            Assert.That(cat.Find("d").Trigger == NewsTrigger.After || cat.Find("e").Trigger == NewsTrigger.After, Is.True);
            Assert.That(cat.Problems.Count, Is.EqualTo(4));
        }

        [Test]
        public void AMissingOrUnknownNetworkFallsBackToOneThatCoversTheTrigger()
        {
            NewsCatalog cat = Load("id: x\ntrigger: border-change\nheadline: hi\n", "id: y\ntrigger: border-change\nnetwork: gazette\nheadline: hi\n");
            Assert.That(cat.Find("x").Network, Is.EqualTo("wire"));
            Assert.That(cat.Find("y").Network, Is.EqualTo("wire"));
            Assert.That(cat.Problems.Count, Is.EqualTo(2));
        }

        [Test]
        public void ANetworkWhoseDomainDoesNotCoverTheTriggerIsReportedAndKept()
        {
            NewsCatalog cat = Load("id: x\ntrigger: border-change\nnetwork: herald\nheadline: hi\n");
            Assert.That(cat.Find("x").Network, Is.EqualTo("herald"));
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void AFileWithNoDelayGetsItsTriggersOwnWait()
        {
            NewsCatalog cat = Load(
                "id: shock\ntrigger: price-shock\nnetwork: herald\nheadline: hi\n",
                "id: border\ntrigger: border-change\nnetwork: herald\nheadline: hi\n",
                "id: birth\ntrigger: faction-born\nnetwork: herald\nheadline: hi\n",
                "id: story\ntrigger: scheduled\nat: 5\nnetwork: herald\nheadline: hi\n");
            Assert.That(cat.Find("shock").DelayMaxDays, Is.EqualTo(3.0));
            Assert.That(cat.Find("border").DelayMaxDays, Is.EqualTo(14.0));
            Assert.That(cat.Find("birth").DelayMinDays, Is.EqualTo(7.0));
            Assert.That(cat.Find("story").DelayMinDays, Is.EqualTo(NewsCatalog.DefaultDelayMinDays));
            Assert.That(cat.Find("story").DelayMaxDays, Is.EqualTo(NewsCatalog.DefaultDelayMaxDays));
        }

        [Test]
        public void AFilesOwnDelayBeatsItsTriggersWait()
        {
            NewsCatalog cat = Load("id: shock\ntrigger: price-shock\ndelay-days: 5-6\nnetwork: herald\nheadline: hi\n");
            Assert.That(cat.Find("shock").DelayMinDays, Is.EqualTo(5.0));
            Assert.That(cat.Find("shock").DelayMaxDays, Is.EqualTo(6.0));
        }

        [Test]
        public void EveryTriggerHasAWaitThatIsAValidRange()
        {
            foreach (NewsTrigger t in System.Enum.GetValues(typeof(NewsTrigger)))
            {
                double lo, hi;
                NewsCatalog.DefaultDelayDays(t, out lo, out hi);
                Assert.That(lo, Is.GreaterThanOrEqualTo(0.0), t.ToString());
                Assert.That(hi, Is.GreaterThan(lo), t.ToString());
            }
        }

        [Test]
        public void NewsFilesDoNotUseParent_AndOtherSlipsAreFilledIn()
        {
            NewsCatalog cat = Load("id: x\nparent: lattice\ntrigger: scheduled\nat: 5\nnetwork: herald\nreach: planet\nimportance: huge\ndelay-days: soon\nbody: {weather} today\n");
            NewsDef n = cat.Find("x");
            Assert.That(n, Is.Not.Null);
            Assert.That(n.SystemOnly, Is.False);
            Assert.That(n.Big, Is.False);
            Assert.That(n.DelayMaxDays, Is.GreaterThan(n.DelayMinDays));
            Assert.That(n.Headline, Is.EqualTo("News from {from}"));
            // parent, reach, importance, delay-days, headline, {weather}
            Assert.That(cat.Problems.Count, Is.EqualTo(6));
        }

        [Test]
        public void CalendarDatesTurnIntoYearsAndBack()
        {
            double y;
            Assert.That(GameCalendar.ToYears(0, 0, 0, out y), Is.True);
            Assert.That(y, Is.EqualTo(0.0));
            foreach (var d in new[] { new[] { 20, 0, 0 }, new[] { 3, 0, 1 }, new[] { 7, 13, 28 }, new[] { 100, 6, 14 } })
            {
                Assert.That(GameCalendar.ToYears(d[0], d[1], d[2], out y), Is.True);
                CalendarDate back = GameCalendar.FromYears(y, 0);
                Assert.That(new[] { (int)back.Year, back.Month, back.Day }, Is.EqualTo(d));
            }
            Assert.That(GameCalendar.ToYears(4, 0, 1, out y), Is.False);   // year 4 is not a leap year here: the fourth year (3) is
            Assert.That(GameCalendar.ToYears(1, 14, 1, out y), Is.False);
            Assert.That(GameCalendar.ToYears(1, 3, 29, out y), Is.False);
        }
    }

    public class NewsWatcherTests
    {
        private const int Sol = 0;
        private const double AuLy = Units.AuInLightYears;
        private const double Day = 1.0 / NewsWatcher.DaysPerYear;

        // Station 0 is 1 AU from Sol. Sol sits still at the origin, so its clock is the galaxy clock.
        private static StationCatalogue Stations()
        {
            return new StationCatalogue(StationTests.SampleStars(false), new List<Station> { new Station("Home", Sol, new Vec3(AuLy, 0.0, 0.0)) });
        }

        private static readonly Vec3 HomeAt = new Vec3(AuLy, 0.0, 0.0);

        private static ShipState ShipAt(double offsetLy, double years) { return new ShipState(HomeAt + new Vec3(offsetLy, 0.0, 0.0), years); }

        private static NewsWatcher Watcher(NewsCatalog news, MessageLog log, bool subscribed = false)
        {
            var ctx = new NewsContext { StationName = st => "Home", StarName = st => "Sol", IsSubscribed = id => subscribed };
            return new NewsWatcher(news, NewsCatalogTests.Networks(), log, ctx);
        }

        private const string Story = "id: story\ntrigger: scheduled\nat: 1\ndelay-days: 0\nnetwork: herald\nheadline: {from} news\nbody: from {star}\n";

        [Test]
        public void AScheduledStoryArrivesAfterTheLightLag_ForASubscriber()
        {
            var log = new MessageLog();
            NewsWatcher w = Watcher(NewsCatalogTests.Load(Story), log, subscribed: true);
            StationCatalogue st = Stations();
            double year1;
            GameCalendar.ToYears(1, 0, 0, out year1);

            // The ship is 0.5 ly from the station. The ping leaves in year 1 and needs half a year to arrive.
            w.Update(ShipAt(0.5, year1 - 0.1), st);
            Assert.That(w.Pending, Is.EqualTo(0));
            w.Update(ShipAt(0.5, year1 + 0.4), st);
            Assert.That(w.Pending, Is.EqualTo(1));
            Assert.That(log.Count, Is.EqualTo(0));
            w.Update(ShipAt(0.5, year1 + 0.51), st);
            Assert.That(log.Count, Is.EqualTo(1));
            Message m = log[0];
            Assert.That(m.Category, Is.EqualTo(NewsWatcher.Category));
            Assert.That(m.Title, Is.EqualTo("Home news"));
            Assert.That(m.Text, Is.EqualTo("from Sol"));
            Assert.That(m.Network, Is.EqualTo("The Herald"));
            Assert.That(m.EventAt, Is.EqualTo(year1).Within(1e-9));
            Assert.That(m.Promo, Is.Empty);
        }

        [Test]
        public void NormalNewsReachesOnlySubscribers_BigNewsReachesEveryoneWithAPromo()
        {
            var normal = new MessageLog();
            NewsWatcher w = Watcher(NewsCatalogTests.Load(Story), normal, subscribed: false);
            w.Update(ShipAt(0.001, 5.0), Stations());
            Assert.That(normal.Count, Is.EqualTo(0));

            var big = new MessageLog();
            NewsWatcher w2 = Watcher(NewsCatalogTests.Load(Story + "importance: big\n"), big, subscribed: false);
            w2.Update(ShipAt(0.001, 5.0), Stations());
            Assert.That(big.Count, Is.EqualTo(1));
            Assert.That(big[0].Promo, Is.EqualTo("Brought to you by The Herald."));
            Assert.That(big[0].Kind, Is.EqualTo("big"));
        }

        [Test]
        public void TheDelayIsWithinItsRange()
        {
            var log = new MessageLog();
            NewsWatcher w = Watcher(NewsCatalogTests.Load("id: story\ntrigger: scheduled\nat: 1\ndelay-days: 10-20\nnetwork: herald\nheadline: hi\n"), log, true);
            double year1;
            GameCalendar.ToYears(1, 0, 0, out year1);
            w.Update(ShipAt(0.0, year1 + 9.9 * Day), Stations());
            Assert.That(w.Pending + log.Count, Is.EqualTo(0));
            w.Update(ShipAt(0.0, year1 + 20.1 * Day), Stations());
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(log[0].SentAt - log[0].EventAt, Is.InRange(10.0 * Day, 20.0 * Day));
        }

        [Test]
        public void AnAfterItemHappensASetTimeAfterTheOneItFollows()
        {
            var log = new MessageLog();
            NewsWatcher w = Watcher(NewsCatalogTests.Load(Story, "id: later\ntrigger: after\nafter: story 2 years\ndelay-days: 0\nnetwork: herald\nheadline: later\n"), log, true);
            w.Update(ShipAt(0.0, 10.0), Stations());
            Assert.That(log.Count, Is.EqualTo(2));
            Assert.That(log[0].SourceId, Is.EqualTo("later"));
            Assert.That(log[0].EventAt - log[1].EventAt, Is.EqualTo(2.0).Within(1e-9));
        }

        [Test]
        public void IfTheFirstNeverHappensNeitherDoesWhatFollowsIt()
        {
            var log = new MessageLog();
            var ctx = new NewsContext { IsSubscribed = id => true, IsFoundingOwner = (st, t) => false };
            var w = new NewsWatcher(NewsCatalogTests.Load(Story + "match: faction founding\n",
                "id: later\ntrigger: after\nafter: story 2 years\ndelay-days: 0\nnetwork: herald\nheadline: later\n"), NewsCatalogTests.Networks(), log, ctx);
            w.Update(ShipAt(0.0, 10.0), Stations());
            Assert.That(log.Count + w.Pending, Is.EqualTo(0));
        }

        [Test]
        public void NewsForOneSystemIsNotHeardFarAway()
        {
            var near = new MessageLog();
            Watcher(NewsCatalogTests.Load(Story + "reach: system\n"), near, true).Update(ShipAt(0.01, 5.0), Stations());
            Assert.That(near.Count, Is.EqualTo(1));

            var far = new MessageLog();
            Watcher(NewsCatalogTests.Load(Story + "reach: system\n"), far, true).Update(ShipAt(2.0, 5.0), Stations());
            Assert.That(far.Count, Is.EqualTo(0));
        }

        [Test]
        public void TheFromLinePicksTheSender_AndNoMatchMeansNoNews()
        {
            var log = new MessageLog();
            NewsWatcher w = Watcher(NewsCatalogTests.Load(Story + "from: station star Proxima Centauri\n"), log, true);
            w.Update(ShipAt(0.0, 5.0), Stations());
            Assert.That(log.Count + w.Pending, Is.EqualTo(0));
        }

        [Test]
        public void TheRealNewsFilesLoadWithoutProblems()
        {
            string root = GoodsTestSetup.DataRoot;
            BroadcasterCatalog nets = BroadcasterCatalog.LoadFolder(root);
            NewsCatalog news = NewsCatalog.LoadFolder(root, nets);
            Assert.That(nets.Problems, Is.Empty);
            Assert.That(news.Problems, Is.Empty);
            Assert.That(news.Find("sol-helios-lattice"), Is.Not.Null);
        }
    }
}
