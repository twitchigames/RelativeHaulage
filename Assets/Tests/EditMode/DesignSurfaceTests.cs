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
    }
}
