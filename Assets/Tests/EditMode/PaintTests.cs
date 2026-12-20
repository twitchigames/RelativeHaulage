using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class PaintTests
    {
        private const double Size = 100.0;
        private static readonly Paint White = new Paint(PaintStyle.Armor, 0xffffff), Red = new Paint(PaintStyle.Armor, 0xd32a20), Glass = new Paint(PaintStyle.Windows, 0x3c3f45);

        private static Vec3[] Floor(double from, double to)
        {
            return new[] { new Vec3(from, 0, 0), new Vec3(from, 0, 2), new Vec3(to, 0, 2), new Vec3(to, 0, 0) };
        }

        private static Surface Make(params Vec3[][] faces)
        {
            return new Surface(faces.Select((Vec3[] corners, int i) => new SurfaceFace(i, "p1", "black", corners, "p1|" + i)).ToList());
        }

        private static Neighbour Between(Surface s, int a, int b) { return s.Faces[a].Beside.FirstOrDefault(n => n != null && n.Face == s.Faces[b]); }

        private static double AreaOf(IEnumerable<PaintedLayer> layers)
        {
            return layers.Sum((PaintedLayer l) => Enumerable.Range(0, l.Triangles.Count / 3).Sum((int t) => Geometry.AreaVector(l.Triangles.Skip(t * 3).Take(3).Select(v => l.Places[v]).ToArray()).Length));
        }

        [Test]
        public void FlatFacesOutsideCornersAndInsideCornersAreToldApart()
        {
            Assert.AreEqual(Bend.Flat, Between(Make(Floor(0, 2), Floor(2, 4)), 0, 1).Bend);
            Vec3[] down = { new Vec3(2, 0, 0), new Vec3(2, 0, 2), new Vec3(2, -2, 2), new Vec3(2, -2, 0) }, up = { new Vec3(2, 0, 0), new Vec3(2, 2, 0), new Vec3(2, 2, 2), new Vec3(2, 0, 2) };
            Assert.AreEqual(Bend.Ridge, Between(Make(Floor(0, 2), down), 0, 1).Bend);
            Assert.AreEqual(Bend.Valley, Between(Make(Floor(0, 2), up), 0, 1).Bend);
        }

        [Test]
        public void AGapBetweenFacesIsAGroove()
        {
            Assert.IsFalse(Between(Make(Floor(0, 2), Floor(2, 4)), 0, 1).Groove);
            Assert.IsTrue(Between(Make(Floor(0, 2), Floor(2.2, 4.2)), 0, 1).Groove);
            Assert.IsNull(Between(Make(Floor(0, 2), Floor(4, 6)), 0, 1));
        }

        [Test]
        public void TheSideOfAPlateFollowsItsPlate()
        {
            var plate = new SurfaceFace(0, "p1", "black", Floor(0, 2), "plate");
            var side = new SurfaceFace(1, "p1", "grey", new[] { new Vec3(2, 0, 0), new Vec3(2, 0, 2), new Vec3(2, -0.2, 2), new Vec3(2, -0.2, 0) }, "side", plate);
            var s = new Surface(new[] { plate, side });
            var book = new PaintBook();
            Assert.IsNull(plate.Beside.FirstOrDefault(n => n != null), "a side is not a neighbour");
            PaintStep step = book.Apply(new[] { s.Faces[0] }, (f, p) => Red);
            Assert.AreEqual(Red.Colour, book.Shown(s.Faces[1]).Colour);
            book.Undo(step);
            Assert.AreNotEqual(Red.Colour, book.Shown(s.Faces[1]).Colour);
            book.Redo(step);
            Assert.AreEqual(Red, book.Shown(s.Faces[0]));
        }

        [Test]
        public void AJointNeitherTearsNorDoublesTheSurface()
        {
            Surface s = Make(Floor(0, 2), Floor(2, 4));
            var book = new PaintBook();
            book.Apply(new[] { s.Faces[0] }, (f, p) => Glass);
            book.Apply(new[] { s.Faces[1] }, (f, p) => Red);
            List<PaintedLayer> with = PaintedMesh.Build(s.Faces, book, Size, true), without = PaintedMesh.Build(s.Faces, book, Size, false);
            Assert.AreEqual(2, without.Count);
            Assert.Greater(with.Count, 2);
            Assert.AreEqual(8.0, AreaOf(with), 1e-9);
            Assert.AreEqual(8.0, AreaOf(without), 1e-9);
        }

        [Test]
        public void TheSamePaintHasNoJoint()
        {
            Surface s = Make(Floor(0, 2), Floor(2, 4));
            var book = new PaintBook();
            book.Apply(s.Faces, (f, p) => Glass);
            Assert.AreEqual(8, PaintedMesh.Build(s.Faces, book, Size, true).Sum(l => l.Places.Count));
        }

        [Test]
        public void PanelDesignsRunAlongTheLongSideAndStopAtItsEnds()
        {
            foreach (Vec3[] corners in new[] { Floor(0, 8), Floor(0, 0.5) })
            {
                PicturePoint[] at = PaintLayout.Lay(corners, Size, 0, 0);
                int longest = Geometry.Distance(corners[0], corners[1]) > Geometry.Distance(corners[1], corners[2]) ? 0 : 1;
                Assert.AreEqual(at[longest].V, at[longest + 1].V, 1e-9);
                double panels = Math.Abs(at[longest].U - at[longest + 1].U);
                Assert.Greater(panels, 0.1);
            }
        }

        [Test]
        public void MirroredFacesGetTheSameDesign()
        {
            Vec3[] hexagon = Enumerable.Range(0, 6).Select(i => new Vec3(20 + Math.Cos(i * Math.PI / 3), Math.Sin(i * Math.PI / 3), 5)).ToArray();
            Vec3[] mirrored = hexagon.Select(p => new Vec3(-p.X, p.Y, p.Z)).Reverse().ToArray();
            double[] a = PaintLayout.Lay(hexagon, Size, Paint.AutomaticDesign, 0).Select(p => p.U).OrderBy(u => u).ToArray(), b = PaintLayout.Lay(mirrored, Size, Paint.AutomaticDesign, 0).Select(p => p.U).OrderBy(u => u).ToArray();
            for (int i = 0; i < 6; i++) Assert.AreEqual(a[i], b[i], 1e-9);
        }

        [Test]
        public void ARowOfWindowsWithGapsIsOneWhole()
        {
            Surface s = Make(Enumerable.Range(0, 10).Select(i => Floor(i * 3, i * 3 + 2)).Concat(new[] { Floor(60, 62) }).ToArray());
            Assert.AreEqual(10, s.Whole(s.Faces[4]).Count);
            Assert.AreEqual(11, s.Alike(s.Faces[4]).Count);
        }

        [Test]
        public void MirroringFindsTheOtherSide()
        {
            Surface s = Make(Floor(1, 3), new[] { new Vec3(-3, 0, 0), new Vec3(-3, 0, 2), new Vec3(-1, 0, 2), new Vec3(-1, 0, 0) });
            Assert.AreEqual(2, s.Mirrored(s.Faces[0], true, false, false).Count);
            Assert.AreEqual(1, s.Mirrored(s.Faces[0], false, true, false).Count);
        }

        [Test]
        public void ALineHitsTheFirstFaceThatLooksAtIt()
        {
            Vec3[] lower = Floor(0, 2).Select(p => p - new Vec3(0, 1, 0)).ToArray();
            Surface s = Make(lower, Floor(0, 2));
            double distance;
            Assert.AreSame(s.Faces[1], s.Hit(new Vec3(1, 5, 1), new Vec3(0, -1, 0), out distance));
            Assert.AreEqual(5.0, distance, 1e-9);
            Assert.IsNull(s.Hit(new Vec3(1, -5, 1), new Vec3(0, 1, 0), out distance), "from behind");
            Assert.IsNull(s.Hit(new Vec3(3, 5, 1), new Vec3(0, -1, 0), out distance), "beside it");
        }

        [Test]
        public void ASimplerModelGetsThePaintOfTheDetailedOne()
        {
            Surface detailed = Make(Enumerable.Range(0, 8).Select(i => Floor(i, i + 1)).ToArray()), simple = new Surface(new[] { new SurfaceFace(0, "p1", "black", Floor(0, 4), "a"), new SurfaceFace(1, "p1", "black", Floor(4, 8), "b") });
            var book = new PaintBook();
            book.Apply(detailed.Faces.Take(4), (f, p) => Red);
            PaintBook far = book.For(detailed, simple);
            Assert.AreEqual(Red, far.Shown(simple.Faces[0]));
            Assert.AreNotEqual(Red, far.Shown(simple.Faces[1]));
        }

        [Test]
        public void PaintSurvivesAFile()
        {
            Surface s = Make(Floor(0, 2), Floor(2, 4));
            var book = new PaintBook();
            book.Apply(new[] { s.Faces[1] }, (f, p) => Red.WithDesign(2).WithTurn(1));
            object read;
            string problem;
            Assert.IsTrue(Json.TryParse(Json.Write(book.Save(s)), out read, out problem), problem);
            PaintBook again = PaintBook.Load((IDictionary<string, object>)read);
            Assert.AreEqual(1, again.Count);
            Assert.AreEqual(book.Shown(s.Faces[1]), again.Shown(s.Faces[1]));
        }

        [TestCase("")] [TestCase("Armor")] [TestCase("99 #ffffff -1 0")] [TestCase("Armor #ggg000 -1 0")] [TestCase("Armor #ffffff -2 0")] [TestCase("Armor #ffffff -1 -1")] [TestCase(null)]
        public void DamagedPaintIsRefused(string text)
        {
            Paint paint;
            Assert.IsFalse(Paint.TryParse(text, out paint));
        }

        [Test, Timeout(5000)]
        public void ManySmallFacesAroundALargeOneAreQuick()
        {
            var faces = new List<Vec3[]> { new[] { new Vec3(-500, -1, -500), new Vec3(-500, -1, 500), new Vec3(500, -1, 500), new Vec3(500, -1, -500) } };
            for (int x = 0; x < 100; x++) for (int z = 0; z < 100; z++) faces.Add(new[] { new Vec3(x, 0, z), new Vec3(x, 0, z + 1), new Vec3(x + 1, 0, z + 1), new Vec3(x + 1, 0, z) });
            Surface s = Make(faces.ToArray());
            Assert.AreEqual(4, s.Faces[5050].Beside.Count(n => n != null));
        }

        [Test]
        public void EveryMaterialOfThePartsHasALook()
        {
            foreach (PartMaterial material in PartsMaterials.All) Assert.IsTrue(PaintBook.Knows(material.Name), material.Name);
        }
    }
}
