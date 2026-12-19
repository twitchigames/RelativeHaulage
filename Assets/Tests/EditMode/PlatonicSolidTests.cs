using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class PlatonicSolidTests
    {
        // Vertices, edges and faces of each solid, which have to satisfy Euler's formula V - E + F = 2.
        [TestCase(SolidKind.Tetrahedron, 4, 6, 4)]
        [TestCase(SolidKind.Cube, 8, 12, 6)]
        [TestCase(SolidKind.Octahedron, 6, 12, 8)]
        [TestCase(SolidKind.Dodecahedron, 20, 30, 12)]
        [TestCase(SolidKind.Icosahedron, 12, 30, 20)]
        public void TheShapeHasTheRightCounts(SolidKind kind, int vertices, int edges, int faces)
        {
            var s = PlatonicSolid.Of(kind);
            Assert.That(s.Vertices.Length, Is.EqualTo(vertices));
            Assert.That(s.EdgeCount, Is.EqualTo(edges));
            Assert.That(s.FaceNormals.Length, Is.EqualTo(faces));
            Assert.That(vertices - edges + faces, Is.EqualTo(2));
        }

        [TestCase(SolidKind.Tetrahedron)]
        [TestCase(SolidKind.Cube)]
        [TestCase(SolidKind.Octahedron)]
        [TestCase(SolidKind.Dodecahedron)]
        [TestCase(SolidKind.Icosahedron)]
        public void EveryEdgeBordersExactlyTwoFacesAndVerticesAreUnitLength(SolidKind kind)
        {
            var s = PlatonicSolid.Of(kind);
            for (int e = 0; e < s.EdgeCount; e++) Assert.That(s.EdgeFaces[e].Length, Is.EqualTo(2), "edge " + e);
            foreach (Vec3 v in s.Vertices) Assert.That(v.Length, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void EachEconomyHasItsOwnShapeAndAShipyardIsAnIcosahedron()
        {
            int mining = TestGoods.Economy("mining"), trade = TestGoods.Economy("trade"), works = TestGoods.Economy("industrial"), farm = TestGoods.Economy("farm");
            Assert.That(PlatonicSolid.ForStation(mining, false), Is.EqualTo(SolidKind.Tetrahedron));
            Assert.That(PlatonicSolid.ForStation(trade, false), Is.EqualTo(SolidKind.Cube));
            Assert.That(PlatonicSolid.ForStation(works, false), Is.EqualTo(SolidKind.Octahedron));
            Assert.That(PlatonicSolid.ForStation(farm, false), Is.EqualTo(SolidKind.Dodecahedron));
            Assert.That(PlatonicSolid.ForStation(mining, true), Is.EqualTo(SolidKind.Icosahedron));
        }

        [Test]
        public void TheRingHasItsRimsPostsAndFaces()
        {
            var s = PlatonicSolid.Of(SolidKind.Ring);
            Assert.That(s.Vertices.Length, Is.EqualTo(48));
            Assert.That(s.EdgeCount, Is.EqualTo(72));
            Assert.That(s.FaceNormals.Length, Is.EqualTo(26));
            Assert.That(48 - 72 + 26, Is.EqualTo(2));
            for (int e = 0; e < s.EdgeCount; e++) Assert.That(s.EdgeFaces[e].Length, Is.EqualTo(2), "edge " + e);
            foreach (Vec3 v in s.Vertices) Assert.That(v.Length, Is.LessThanOrEqualTo(1.0));
            foreach (Vec3 n in s.FaceNormals) Assert.That(n.Length, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void EveryRingEdgeJoinsTwoVerticesThatShareItsFaces()
        {
            var s = PlatonicSolid.Of(SolidKind.Ring);
            for (int e = 0; e < s.EdgeCount; e++)
            {
                Vec3 a = s.Vertices[s.Edges[e, 0]], b = s.Vertices[s.Edges[e, 1]];
                foreach (int f in s.EdgeFaces[e])
                {
                    // Both ends of an edge are the same distance along the normal of each face the edge borders.
                    double da = a.Dot(s.FaceNormals[f]), db = b.Dot(s.FaceNormals[f]);
                    Assert.That(da, Is.EqualTo(db).Within(1e-9), "edge " + e + " face " + f);
                }
            }
        }

        [Test]
        public void TheRingCanBeNamedInAnEconomyFile()
        {
            Assert.That(System.Enum.TryParse("Ring", true, out SolidKind kind), Is.True);
            Assert.That(kind, Is.EqualTo(SolidKind.Ring));
        }
    }
}
