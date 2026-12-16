using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class KnownStationsTests
    {
        private const int Sol = 0, Proxima = 1;
        private const double AuLy = Units.AuInLightYears;

        // Station 0 and 1 were there from the start. Station 2 is founded in year 5, and station 3 in year 1 far from the others.
        private static StationCatalogue Catalogue()
        {
            var list = new List<Station>
            {
                new Station("Home", Sol, new Vec3(AuLy, 0.0, 0.0)),
                new Station("Outpost", Proxima, new Vec3(1e-4, 0.0, 0.0)),
                new Station("Colony", Proxima, new Vec3(2e-4, 0.0, 0.0), 5.0),
                new Station("Sol Colony", Sol, new Vec3(2.0 * AuLy, 0.0, 0.0), 1.0),
            };
            return new StationCatalogue(StationTests.SampleStars(true), list);
        }

        private static ShipState AtProxima(double years) { return new ShipState(new Vec3(4.24, 0.0, 0.0), years); }

        private static KnownStations Started(StationCatalogue st)
        {
            var known = new KnownStations();
            known.Reset(st);
            return known;
        }

        [Test]
        public void Reset_KnowsOnlyTheHandMadeStations()
        {
            KnownStations known = Started(Catalogue());
            Assert.That(known.Ready, Is.True);
            Assert.That(known.Count, Is.EqualTo(2));
            Assert.That(known.Contains(0), Is.True);
            Assert.That(known.Contains(1), Is.True);
            Assert.That(known.Contains(2), Is.False);
            Assert.That(known.Contains(3), Is.False);
        }

        [Test]
        public void Update_LearnsStationsInRangeInTheOrderFound()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            known.Update(st, AtProxima(10.0), 1.0);
            Assert.That(known.Indices, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(known.Contains(3), Is.False);   // 4 ly away
        }

        [Test]
        public void Update_SkipsAStationNotFoundedYet()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            known.Update(st, AtProxima(2.0), 1.0);
            Assert.That(known.Contains(2), Is.False);
        }

        [Test]
        public void Update_DoesNotFindAForgottenStationAgain()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            known.Forget(2);
            known.Forget(1);
            known.Update(st, AtProxima(10.0), 1.0);
            Assert.That(known.Contains(1), Is.False);
            Assert.That(known.Contains(2), Is.False);
        }

        [Test]
        public void Forget_RemovesTheStationAndKeepsTheOrderOfTheRest()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            known.Update(st, AtProxima(10.0), 1.0);
            known.Forget(0);
            Assert.That(known.Indices, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(known.Count, Is.EqualTo(2));
        }

        [Test]
        public void LearnAtStar_BringsBackAForgottenStation()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            known.Forget(1);
            int found = known.LearnAtStar(st, Proxima, AtProxima(10.0));
            Assert.That(found, Is.EqualTo(2));
            Assert.That(known.Contains(1), Is.True);
            Assert.That(known.Contains(2), Is.True);
            known.Forget(1);
            known.Update(st, AtProxima(10.0), 1.0);
            Assert.That(known.Contains(1), Is.False);   // forgotten again, and flying past does not find it
        }

        [Test]
        public void LearnAtStar_WithAShipSkipsStationsNotFoundedYet()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            Assert.That(known.LearnAtStar(st, Proxima, AtProxima(2.0)), Is.EqualTo(1));
            Assert.That(known.Contains(2), Is.False);
        }

        [Test]
        public void LearnAtStar_WithNoShipCountsEveryStationAtTheStar()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            Assert.That(known.LearnAtStar(st, Proxima, null), Is.EqualTo(2));
            Assert.That(known.Contains(2), Is.True);
        }

        [Test]
        public void Reset_ClearsEverythingIncludingForgottenStations()
        {
            StationCatalogue st = Catalogue();
            KnownStations known = Started(st);
            known.Update(st, AtProxima(10.0), 1.0);
            known.Forget(1);
            known.Reset(st);
            Assert.That(known.Indices, Is.EqualTo(new[] { 0, 1 }));
            known.Update(st, AtProxima(10.0), 1.0);
            Assert.That(known.Contains(2), Is.True);
        }

        [Test]
        public void Clear_EmptiesTheListUntilItIsResetAgain()
        {
            KnownStations known = Started(Catalogue());
            known.Clear();
            Assert.That(known.Ready, Is.False);
            Assert.That(known.Count, Is.EqualTo(0));
        }
    }
}
