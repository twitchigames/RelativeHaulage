using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class DesignSurfaceTests
    {
        private static readonly Dictionary<string, double> AsItComes = new Dictionary<string, double>();

        /// <summary>A ball (p1) with a beam on two sides (p2, p3) and a ring at the end of the first beam (p4).</summary>
        private static Design Station()
        {
            Design design = DesignSteps.Add(new Design("Test", DesignKind.Station), "ball", AsItComes, null);
            foreach (string side in new[] { "left", "right" }) design = DesignSteps.Add(design, "pole", AsItComes, new DesignJoint("p1", side, "start", 0));
            return DesignSteps.Add(design, "ring", AsItComes, new DesignJoint("p2", "end", "bottom", 0));
        }

        private static Surface SurfaceOf(Design design, Surface before = null) { return DesignSurface.Of(DesignSteps.Build(design, 0), before); }
        private static SurfacePart Part(Surface surface, string id) { return surface.Parts.Single(p => p.Id == id); }
        private static Design Longer(Design design, string beam) { return DesignSteps.Change(design, beam, new Dictionary<string, double> { { "length", 500 } }); }

        [Test]
        public void APartThatStaysTheSameIsNotMadeAgain()
        {
            Design design = Station();
            Surface before = SurfaceOf(design), after = SurfaceOf(Longer(design, "p2"), before);
            Assert.AreSame(Part(before, "p1"), Part(after, "p1"));
            Assert.AreSame(Part(before, "p3"), Part(after, "p3"));
            Assert.IsFalse(Part(after, "p2").IsMoved(Part(before, "p2")), "the beam itself has another shape");
        }

        [Test]
        public void APartThatMovesAlongKeepsItsShape()
        {
            Design design = Station();
            Surface before = SurfaceOf(design), after = SurfaceOf(Longer(design, "p2"), before);
            SurfacePart was = Part(before, "p4"), now = Part(after, "p4");
            Assert.AreNotSame(was, now);
            Assert.IsTrue(now.IsMoved(was));
            DesignPlacement way = now.Placement.Of(was.Placement.Inverse());
            for (int i = 0; i < was.Faces.Count; i++) Assert.Less(Geometry.Distance(way.Point(was.Faces[i].Centre), now.Faces[i].Centre), 1e-6);
        }

        [Test]
        public void NeighboursAreTheSameAsWhenAllFacesAreSearchedTogether()
        {
            Surface made = SurfaceOf(Station());
            var copies = new Dictionary<SurfaceFace, SurfaceFace>();
            foreach (SurfaceFace f in made.Faces) copies[f] = new SurfaceFace(f.Id, f.Part, f.Material, f.Corners, f.Key, f.Owner != null ? copies[f.Owner] : null, f.IsFloor);
            var searched = new Surface(made.Faces.Select(f => copies[f]).ToList());
            for (int i = 0; i < made.Faces.Count; i++)
                CollectionAssert.AreEqual(searched.Faces[i].Beside.Select(n => n != null), made.Faces[i].Beside.Select(n => n != null), made.Faces[i].Key);
        }

        [Test]
        public void ANeighbourBelongsToTheSamePart()
        {
            foreach (SurfaceFace f in SurfaceOf(Station()).Faces)
                foreach (Neighbour n in f.Beside) if (n != null) Assert.AreEqual(f.Part, n.Face.Part);
        }

        // ---- Names ----

        private static Dictionary<string, double> Smallest(PartType type, double plates)
        {
            return type.Options.Where(o => o.Choices == null).ToDictionary(o => o.Key, o => o.Key == PartsLibrary.PlatesKey ? plates : o.Min);
        }

        /// <summary>The faces of one part that stands alone.</summary>
        private static IReadOnlyList<SurfaceFace> FacesOf(PartType type, Dictionary<string, double> options)
        {
            PartShape shape = type.Shape(options, 0);
            var part = new DesignPart("p1", type.Id, options, null);
            return DesignSurface.Of(new[] { new PlacedPart(part, shape, DesignPlacement.Identity, shape.Faces, 1) }).Faces;
        }

        /// <summary>Faces of very small parts lie closer together than the steps that their names count in.</summary>
        [Test]
        public void EveryFaceOfTheSmallestPartsHasANameOfItsOwn([Values(1, 3, 5)] int plates)
        {
            foreach (PartType type in PartsLibrary.All)
            {
                IReadOnlyList<SurfaceFace> faces = FacesOf(type, Smallest(type, plates));
                Assert.AreEqual(faces.Count, faces.Select(f => f.Key).Distinct().Count(), type.Id);
            }
        }

        [Test]
        public void TheFirstFaceToPaintKeepsThePlainName()
        {
            PartType type = PartsLibrary.Find("blocks");
            List<SurfaceFace> faces = FacesOf(type, Smallest(type, 1)).ToList();
            int numbered = 0;
            foreach (SurfaceFace face in faces.Where(IsNumbered))
            {
                string plain = face.Key.Substring(0, face.Key.LastIndexOf('|'));
                SurfaceFace first = faces.Single(f => f.Key == plain);
                Assert.IsTrue(Surface.IsMain(first) ? !Surface.IsMain(face) || first.Id < face.Id : !Surface.IsMain(face), face.Key);
                numbered++;
            }
            Assert.Greater(numbered, 0, "this part no longer has faces that lie so close together, so this test needs another one");
        }

        [Test]
        public void AFaceKeepsItsNameWhenASocketIsCovered()
        {
            foreach (PartType type in PartsLibrary.All.Where(t => !t.IsDetail))
            {
                Dictionary<string, double> options = Smallest(type, 1);
                Design design = DesignSteps.Add(new Design("Test", DesignKind.Station), type.Id, options, null);
                IReadOnlyList<SurfaceFace> open = Part(SurfaceOf(design), "p1").Faces;
                var names = new HashSet<(Vec3, string)>(open.Select(f => (f.Centre, f.Key)));
                foreach (PartSocket socket in type.Shape(options, 0).Sockets) design = DesignSteps.Add(design, "pole", AsItComes, new DesignJoint("p1", socket.Name, "start", 0));
                IReadOnlyList<SurfaceFace> left = Part(SurfaceOf(design), "p1").Faces;
                Assert.Less(left.Count, open.Count, type.Id);
                foreach (SurfaceFace face in left) Assert.IsTrue(names.Contains((face.Centre, face.Key)), type.Id + " " + face.Key);
            }
        }

        [Test]
        public void PaintOnAVerySmallPartStaysOnOneFaceInAFile()
        {
            PartType type = PartsLibrary.Find("blocks");
            Dictionary<string, double> options = Smallest(type, 1);
            Design design = DesignSteps.Add(new Design("Test", DesignKind.Station), type.Id, options, null);
            Surface surface = SurfaceOf(design);
            SurfaceFace painted = surface.Faces.First(f => Surface.IsMain(f) && IsNumbered(f));
            var book = new PaintBook();
            book.Apply(new[] { painted }, (face, shown) => new Paint(PaintStyle.Armor, 0xd32a20));
            PaintBook loaded = PaintBook.Load(book.Save(surface));
            CollectionAssert.AreEqual(new[] { painted.Id }, SurfaceOf(design).Faces.Where(f => loaded.Own(f).HasValue).Select(f => f.Id));
        }

        /// <summary>A plain name has the part, the number of corners, the place and the way the face looks.</summary>
        private static bool IsNumbered(SurfaceFace face) { return face.Key.Count(c => c == '|') > 7; }
    }
}
