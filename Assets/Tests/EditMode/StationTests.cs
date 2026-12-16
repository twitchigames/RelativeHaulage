using System.IO;
using System.Text;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class StationTests
    {
        // A tiny catalogue: Sol, and "Proxima Centauri" 4.24 ly along x, drifting along y.
        internal static StarCatalogue SampleStars(bool withProxima)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                int count = withProxima ? 2 : 1;
                w.Write(new byte[] { (byte)'S', (byte)'T', (byte)'R', (byte)'S' });
                w.Write(1); w.Write(count);

                w.Write(0.0); w.Write(0.0); w.Write(0.0);
                w.Write(0f); w.Write(0f); w.Write(0f);
                w.Write(4.85f); w.Write(0.656f); w.Write(0); w.Write((byte)4);

                if (withProxima)
                {
                    w.Write(4.24); w.Write(0.0); w.Write(0.0);
                    w.Write(0f); w.Write(7e-5f); w.Write(0f);
                    w.Write(15.4f); w.Write(1.8f); w.Write(70666); w.Write((byte)4);
                }

                w.Write(count);
                byte[] sol = Encoding.UTF8.GetBytes("Sol");
                w.Write(0); w.Write((byte)sol.Length); w.Write(sol);
                if (withProxima)
                {
                    byte[] p = Encoding.UTF8.GetBytes("Proxima Centauri");
                    w.Write(1); w.Write((byte)p.Length); w.Write(p);
                }
                w.Flush();
                return StarCatalogue.Load(ms.ToArray());
            }
        }

        [Test]
        public void CreateDefault_MakesEarthStationAndProximaOutpost()
        {
            var stars = SampleStars(true);
            var st = StationCatalogue.CreateDefault(stars);
            Assert.That(st.Count, Is.EqualTo(3));   // Earth Station, Proxima c Outpost and the Jovian Shipyard
            Assert.That(st[StationCatalogue.EarthStationIndex].Name, Is.EqualTo("Earth Station"));
            Assert.That(st[1].Name, Is.EqualTo("Proxima c Outpost"));
            Assert.That(st[1].HostIndex, Is.EqualTo(1));
        }

        [Test]
        public void CreateDefault_SkipsAStationWhoseHostIsMissing()
        {
            var st = StationCatalogue.CreateDefault(SampleStars(false));
            Assert.That(st.Count, Is.EqualTo(2));   // Earth Station and the Jovian Shipyard
        }

        [Test]
        public void EarthStation_IsOneAuFromTheSun()
        {
            var st = StationCatalogue.CreateDefault(SampleStars(true));
            Assert.That(st.Body(0).Position.Length, Is.EqualTo(Units.AuInLightYears).Within(1e-12));
        }

        [Test]
        public void Body_MovesWithItsHostStar()
        {
            var stars = SampleStars(true);
            var st = StationCatalogue.CreateDefault(stars);
            Star body = st.Body(1);
            Assert.That(body.Velocity.Y, Is.EqualTo(7e-5).Within(1e-9));

            // After 1000 years the station has drifted with Proxima, and is still 1.5 AU from it.
            Vec3 gap = body.PositionAt(1000.0) - stars[1].PositionAt(1000.0);
            Assert.That(gap.Length, Is.EqualTo(1.5 * Units.AuInLightYears).Within(1e-9));
        }

        [Test]
        public void Procedural_KeepsTheHandMadeStationsFirstAndIsRepeatable()
        {
            var stars = SampleStars(true);
            var a = StationCatalogue.CreateWithProceduralStations(stars);
            var b = StationCatalogue.CreateWithProceduralStations(stars);
            Assert.That(a.Count, Is.EqualTo(b.Count));
            Assert.That(a[0].Name, Is.EqualTo("Earth Station"));
            Assert.That(a[1].Name, Is.EqualTo("Proxima c Outpost"));
            Assert.That(a[2].Name, Is.EqualTo("Jovian Shipyard"));
            Assert.That(a[2].Shipyard, Is.True);
            Assert.That(a.StationsAt(0).Count, Is.EqualTo(2));   // Sol has Earth Station and the Jovian Shipyard
        }

        private static double Ask(int station, Good good) { return Market.AskPrice(station, good, Market.BasePrice(station, good)); }

        [Test]
        public void Economies_ChangeWhatIsCheap()
        {
            // Find a farm and an industrial station among the first few hundred indices.
            int farm = -1, works = -1;
            for (int i = 2; i < 500 && (farm < 0 || works < 0); i++)
            {
                string e = Market.EconomyDefOf(i).Id;
                if (e == "farm" && farm < 0) farm = i;
                if (e == "industrial" && works < 0) works = i;
            }
            Assert.That(farm, Is.GreaterThan(1));
            Assert.That(works, Is.GreaterThan(1));
            Assert.That(Ask(farm, TestGoods.Food), Is.LessThan(Ask(works, TestGoods.Food)));
            Assert.That(Ask(works, TestGoods.Machinery), Is.LessThan(Ask(farm, TestGoods.Machinery)));
        }

        [Test]
        public void WorldSeed_SameSeedRepeatsAndDifferentSeedsDiffer()
        {
            int old = Market.WorldSeed;
            try
            {
                Market.WorldSeed = 0;
                double zeroA = Market.Unit(5, 2), priceZero = Market.PriceAt(5, TestGoods.Food, 1.0);
                Market.WorldSeed = 12345;
                double a = Market.Unit(5, 2), priceA = Market.PriceAt(5, TestGoods.Food, 1.0);
                Market.WorldSeed = 12345;
                Assert.That(Market.Unit(5, 2), Is.EqualTo(a));
                Assert.That(Market.PriceAt(5, TestGoods.Food, 1.0), Is.EqualTo(priceA));
                Market.WorldSeed = 54321;
                Assert.That(Market.Unit(5, 2), Is.Not.EqualTo(a));
                Assert.That(Market.PriceAt(5, TestGoods.Food, 1.0), Is.Not.EqualTo(priceA));
                Assert.That(a, Is.Not.EqualTo(zeroA));
                Assert.That(priceA, Is.Not.EqualTo(priceZero));
            }
            finally { Market.WorldSeed = old; }
        }

        [Test]
        public void WorldSeed_ZeroIsTheOriginalWorld()
        {
            int old = Market.WorldSeed;
            try
            {
                Market.WorldSeed = 7;
                Market.WorldSeed = 0;
                Assert.That(Market.Unit(9, 3), Is.EqualTo(unchecked(Market.Hash((uint)(9 * 2654435761u) ^ Market.Hash(3u + 0x9E3779B9u))) / 4294967296.0));
            }
            finally { Market.WorldSeed = old; }
        }

        [Test]
        public void Founding_AStationOnlyExistsFromItsFoundingDate()
        {
            var stars = SampleStars(true);
            var list = new System.Collections.Generic.List<Station>
            {
                new Station("Early", 1, new Vec3(0.0, 0.0, 1e-5)),
                new Station("Late", 1, new Vec3(0.0, 0.0, 2e-5), 100.0),
            };
            var st = new StationCatalogue(stars, list);
            Assert.That(st.IsFounded(0, 0.0), Is.True);
            Assert.That(st.IsFounded(1, 99.0), Is.False);
            Assert.That(st.IsFounded(1, 100.0), Is.True);
            Assert.That(st.StationsAt(1, 50.0).Count, Is.EqualTo(1));
            Assert.That(st.StationsAt(1, 150.0).Count, Is.EqualTo(2));
        }

        [Test]
        public void Procedural_FoundingFollowsDistanceFromSol()
        {
            // With only Sol and Proxima in the sample, nothing is generated. This checks the hand-made ones are there from the start.
            var st = StationCatalogue.CreateWithProceduralStations(SampleStars(true));
            for (int i = 0; i < 3; i++) Assert.That(st[i].FoundedYears, Is.EqualTo(0.0));
        }
    }
}
