using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class DesignLevelsTests
    {
        private static readonly Paint Red = new Paint(PaintStyle.Armor, 0xd32a20);

        /// <summary>A ball with a beam, and a ring that turns, with the ball painted red.</summary>
        private static string PaintedStation()
        {
            var design = new Design("Test", DesignKind.Station);
            foreach (string type in new[] { "ball", "pole", "ring" })
            {
                Snap place = DesignSnap.Find(design, type, new Dictionary<string, double>(), SnapAim.Near(new Vec3(300, type == "ring" ? 300 : 0, 0)));
                design = DesignSteps.Add(design, type, place.Options, place.Joint);
            }
            Surface surface = DesignSurface.Of(DesignSteps.Build(design, 0));
            var book = new PaintBook();
            book.Apply(surface.Faces.Where(f => f.Part == "p1" && Surface.IsMain(f)), (f, p) => Red);
            return DesignFile.Write(design.WithPaint(book.Save(surface)));
        }

        private static List<List<DesignPiece>> Built(string text)
        {
            List<List<DesignPiece>> levels;
            string problem;
            Assert.IsTrue(DesignLevels.TryBuild(text, out levels, out problem), problem);
            return levels;
        }

        private static int Triangles(IEnumerable<DesignPiece> pieces) { return pieces.Sum(p => p.Layers.Sum(l => l.Triangles.Count / 3)); }

        [Test]
        public void EveryLevelIsSimplerThanTheOneBefore()
        {
            List<List<DesignPiece>> levels = Built(PaintedStation());
            Assert.AreEqual(3, levels.Count);
            Assert.Less(Triangles(levels[1]), Triangles(levels[0]));
            Assert.Less(Triangles(levels[2]), Triangles(levels[1]));
            Assert.Greater(Triangles(levels[2]), 0);
        }

        [Test]
        public void ThePaintIsThereAtEveryLevel()
        {
            foreach (List<DesignPiece> level in Built(PaintedStation()))
                Assert.IsTrue(level.SelectMany(p => p.Layers).Any(l => l.Style == Red.Style && l.Colour == Red.Colour));
        }

        [Test]
        public void JointsAreOnlyMadeForCloseBy()
        {
            var trims = new[] { PaintStyle.Frame, PaintStyle.Lip, PaintStyle.Gasket, PaintStyle.Heat };
            List<bool> withTrims = Built(PaintedStation()).Select(level => level.SelectMany(p => p.Layers).Any(l => trims.Contains(l.Style))).ToList();
            Assert.AreEqual(new[] { true, false, false }, withTrims);
        }

        [Test]
        public void ARingTurnsByItselfAndAlikeAtEveryLevel()
        {
            List<List<DesignPiece>> levels = Built(PaintedStation());
            Assert.AreEqual(3, levels[0].Count, "close by, every part is a piece");
            Assert.AreEqual(2, levels[1].Count, "further away, the ring and the rest");
            DesignSpin[] spins = levels.Select(level => level.Single(p => p.Spin != null).Spin).ToArray();
            Assert.AreSame(spins[0], spins[1]);
            Assert.AreSame(spins[0], spins[2]);
        }

        [Test]
        public void WhatStandsOnARingTurnsWithItAndDetailsJoinTheirPart()
        {
            Design design;
            string problem;
            Assert.IsTrue(DesignFile.TryRead(PaintedStation(), out design, out problem), problem);
            foreach (string host in new[] { "p1", "p3" })
            {
                SurfaceFace face = DesignSurface.Of(DesignSteps.Build(design, 0)).Faces.First(f => f.Part == host && Surface.IsMain(f));
                foreach (string type in new[] { "lamp", "dish" })
                {
                    Snap place = DesignDetail.Find(design, type, new Dictionary<string, double>(), face, face.Centre);
                    design = DesignSteps.Add(design, type, place.Options, place.Joint);
                }
            }
            List<List<DesignPiece>> levels = Built(DesignFile.Write(design));
            DesignSpin spin = levels[0].Single(p => p.Name == "p3").Spin;
            Assert.IsNotNull(spin);
            Assert.AreEqual(new[] { "p1", "p2", "p3", "p5", "p7" }, levels[0].Select(p => p.Name).ToArray(), "the lamps are part of what they stand on, the dishes are not");
            Assert.IsNull(levels[0].Single(p => p.Name == "p5").Spin, "a dish on the ball");
            Assert.AreSame(spin, levels[0].Single(p => p.Name == "p7").Spin, "a dish on the ring");
            Assert.AreEqual(2, levels[1].Count, "further away, the ring with its dish and the rest");
        }

        [Test]
        public void DecalsAreThereAtEveryLevelAndTurnWithTheirPart()
        {
            Design design;
            string problem;
            Assert.IsTrue(DesignFile.TryRead(PaintedStation(), out design, out problem), problem);
            SurfaceFace face = DesignSurface.Of(DesignSteps.Build(design, 0)).Faces.First(f => f.Part == "p3" && Surface.IsMain(f));
            var session = new DesignerSession(design);
            session.AddDecal(new Decal(0, "p3", DecalSource.Text, "RAN", session.DecalSpot(face, face.Centre), 10.0, 1.0, 0.0, 0xffffff), false);
            foreach (List<DesignPiece> level in Built(DesignFile.Write(session.Design)))
            {
                DesignPiece carrier = level.Single(p => p.Decals.Count > 0);
                Assert.IsNotNull(carrier.Spin);
                Assert.Greater(carrier.Decals.Sum(l => l.Shape.Triangles.Count), 0);
            }
        }

        [Test]
        public void ADamagedDesignIsRefusedWithAReason()
        {
            string good = PaintedStation();
            var bad = new[] { "", "x", "{}", good.Substring(0, good.Length / 2), good.Replace("\"ring\"", "\"wheel\""), good.Replace("\"station\"", "\"ship\""), DesignFile.Write(new Design("Empty", DesignKind.Station)) };
            foreach (string text in bad)
            {
                List<List<DesignPiece>> levels;
                string problem;
                Assert.IsFalse(DesignLevels.TryBuild(text, out levels, out problem));
                Assert.IsNotEmpty(problem);
                Assert.IsNull(levels);
            }
        }

        [Test]
        public void SeveralStationsCanBeBuiltAtOnce()
        {
            string text = PaintedStation();
            int expected = Triangles(Built(text)[0]);
            Task<int>[] builds = Enumerable.Range(0, 8).Select(i => Task.Run(() => Triangles(Built(text)[0]))).ToArray();
            Task.WaitAll(builds);
            Assert.IsTrue(builds.All(b => b.Result == expected));
        }
    }
}
