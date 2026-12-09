using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RelativisticTrader.Core.Tests
{
    public class StarCatalogueTests
    {
        // Build a tiny catalogue in memory using the same layout as BakeStars.py.
        private static byte[] BuildSample()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(new byte[] { (byte)'S', (byte)'T', (byte)'R', (byte)'S' });
                w.Write(1);   // version
                w.Write(2);   // count

                // Star 0: Sol
                w.Write(0.0); w.Write(0.0); w.Write(0.0);
                w.Write(0f); w.Write(0f); w.Write(0f);
                w.Write(4.85f); w.Write(0.656f); w.Write(0); w.Write((byte)4);

                // Star 1: 6 ly along x, drifting at 1e-4 c along y, radial velocity estimated
                w.Write(6.0); w.Write(0.0); w.Write(0.0);
                w.Write(0f); w.Write(1e-4f); w.Write(0f);
                w.Write(13.2f); w.Write(0.65f); w.Write(87665); w.Write((byte)5);

                // Names
                w.Write(2);
                byte[] sol = Encoding.UTF8.GetBytes("Sol");
                w.Write(0); w.Write((byte)sol.Length); w.Write(sol);
                byte[] b = Encoding.UTF8.GetBytes("Barnard's Star");
                w.Write(1); w.Write((byte)b.Length); w.Write(b);

                w.Flush();
                return ms.ToArray();
            }
        }

        [Test]
        public void Load_ReadsRecordsAndNames()
        {
            var cat = StarCatalogue.Load(BuildSample());

            Assert.That(cat.Count, Is.EqualTo(2));
            Assert.That(cat[StarCatalogue.SolIndex].Name, Is.EqualTo("Sol"));
            Assert.That(cat[1].Position.X, Is.EqualTo(6.0).Within(1e-12));
            Assert.That(cat[1].Velocity.Y, Is.EqualTo(1e-4).Within(1e-9));
            Assert.That(cat[1].HygId, Is.EqualTo(87665));
            Assert.That(cat[1].VelocityEstimated, Is.True);
            Assert.That(cat[0].VelocityEstimated, Is.False);
        }

        [Test]
        public void ProperNamed_ListsStarsFlaggedWithAProperName()
        {
            var cat = StarCatalogue.Load(BuildSample());
            Assert.That(cat[0].ProperNamed, Is.True);
            Assert.That(cat.ProperNamed, Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void TryFindByName_IgnoresCase()
        {
            var cat = StarCatalogue.Load(BuildSample());
            int index;
            Assert.That(cat.TryFindByName("barnard's star", out index), Is.True);
            Assert.That(index, Is.EqualTo(1));
            Assert.That(cat.TryFindByName("Nowhere", out index), Is.False);
        }

        [Test]
        public void PositionAt_MovesInAStraightLine()
        {
            var cat = StarCatalogue.Load(BuildSample());
            Vec3 later = cat[1].PositionAt(1000.0);
            Assert.That(later.X, Is.EqualTo(6.0).Within(1e-9));
            Assert.That(later.Y, Is.EqualTo(0.1).Within(1e-6));   // 1e-4 ly/yr * 1000 yr
        }

        [Test]
        public void Load_RejectsBadHeader()
        {
            var bad = BuildSample();
            bad[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => StarCatalogue.Load(bad));
        }

        [Test]
        public void RealCatalogue_LoadsAndMatchesKnownStars()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/stars.bytes");
            if (asset == null) Assert.Ignore("Assets/Data/stars.bytes not found; copy it into the project first.");

            var cat = StarCatalogue.Load(asset.bytes);
            Assert.That(cat.Count, Is.GreaterThan(100000));

            Assert.That(cat[StarCatalogue.SolIndex].Name, Is.EqualTo("Sol"));
            Assert.That(cat[StarCatalogue.SolIndex].Position.Length, Is.EqualTo(0.0).Within(1e-12));

            int i;
            Assert.That(cat.TryFindByName("Proxima Centauri", out i), Is.True);
            Assert.That(cat[i].Position.Length, Is.EqualTo(4.22).Within(0.05));   // light-years

            Assert.That(cat.TryFindByName("Barnard's Star", out i), Is.True);
            double kms = cat[i].Velocity.Length * 299792.458;
            Assert.That(kms, Is.EqualTo(140.0).Within(15.0));                     // about 140 km/s
        }
    }
}
