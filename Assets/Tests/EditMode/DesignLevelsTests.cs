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
            foreach (List<DesignPiece> level in levels) Assert.AreEqual(2, level.Select(p => p.Name).Distinct().Count(), "the ring and the rest");
            DesignSpin[] spins = levels.Select(level => level.Where(p => p.Spin != null).Select(p => p.Spin).Distinct().Single()).ToArray();
            Assert.AreSame(spins[0], spins[1]);
            Assert.AreSame(spins[0], spins[2]);
        }

        [Test]
        public void WhatStandsOnARingTurnsWithIt()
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
            for (int level = 0; level < levels.Count; level++)
            {
                List<PlacedPart> parts = DesignSteps.Build(design, level);
                int onTheRing = parts.Where(p => p.Part.Id == "p3" || p.RidesOn == "p3").Sum(p => p.Faces.Sum(f => f.Corners.Length - 2));
                Assert.AreEqual(3, parts.Count(p => p.Part.Id == "p3" || p.RidesOn == "p3"), "the ring, a lamp and a dish");
                List<DesignPiece> turning = levels[level].Where(p => p.Spin != null).ToList(), standing = levels[level].Where(p => p.Spin == null).ToList();
                Assert.AreEqual(1, turning.Select(p => p.Spin).Distinct().Count());
                Assert.GreaterOrEqual(Triangles(turning), onTheRing);
                Assert.GreaterOrEqual(Triangles(standing), parts.Sum(p => p.Faces.Sum(f => f.Corners.Length - 2)) - onTheRing);
            }
        }

        [Test]
        public void EverythingOfOneMaterialIsDrawnTogetherAndNoMeshIsTooLarge()
        {
            Design design;
            string problem;
            string path = System.IO.Path.Combine(UnityEngine.Application.dataPath, "StreamingAssets/Designs/station.design");
            Assert.IsTrue(DesignFile.TryRead(System.IO.File.ReadAllText(path), out design, out problem), problem);
            List<PlacedPart> parts = DesignSteps.Build(design, 0);
            Surface surface = DesignSurface.Of(parts);
            List<PaintedLayer> byPart = parts.SelectMany(p => PaintedMesh.Build(surface.Faces.Where(f => f.Part == p.Part.Id), PaintBook.Load(design.Paint), DesignSurface.UsualSize(design.Kind), true)).ToList();

            List<DesignPiece> pieces = Built(DesignFile.Write(design))[0];
            List<PaintedLayer> merged = pieces.SelectMany(p => p.Layers).ToList();
            Assert.Less(merged.Count, byPart.Count / 2);
            Assert.AreEqual(Area(byPart), Area(merged), Area(byPart) * 1e-9, "nothing is lost where a large material is split");
            foreach (PaintedLayer layer in merged)
            {
                Assert.AreEqual(layer.Places.Count, layer.Normals.Count);
                Assert.AreEqual(layer.Places.Count, layer.PicturePoints.Count);
                Assert.Less(layer.Triangles.Max(), layer.Places.Count);
            }
            Assert.Less(pieces.Max(p => p.Layers.Sum(l => l.Places.Count)), 12100);
        }

        private static double Area(IEnumerable<PaintedLayer> layers)
        {
            double area = 0.0;
            foreach (PaintedLayer l in layers)
                for (int t = 0; t < l.Triangles.Count; t += 3)
                    area += Geometry.Cross(l.Places[l.Triangles[t + 1]] - l.Places[l.Triangles[t]], l.Places[l.Triangles[t + 2]] - l.Places[l.Triangles[t]]).Length * 0.5;
            return area;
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
