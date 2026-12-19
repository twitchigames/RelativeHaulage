using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class ObjModelTests
    {
        private const string Quad = "# a square\nv 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nf 1 2 3 4\n";

        [Test]
        public void AQuadBecomesTwoTriangles()
        {
            ObjModel m = ObjModel.Parse(Quad);
            Assert.That(m.VertexCount, Is.EqualTo(4));
            Assert.That(m.Triangles, Is.EqualTo(new[] { 0, 1, 2, 0, 2, 3 }));
            Assert.That(m.Normals, Is.Null);
            Assert.That(m.Uvs, Is.Null);
            Assert.That(m.Positions[3], Is.EqualTo(1f));
        }

        [Test]
        public void SharedCornersAreOneVertexAndDifferentNormalsAreNot()
        {
            string text = "v 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 1\nvn 0 0 -1\nf 1//1 2//1 3//1\nf 1//2 3//2 2//2\n";
            ObjModel m = ObjModel.Parse(text);
            Assert.That(m.Triangles.Length, Is.EqualTo(6));
            Assert.That(m.VertexCount, Is.EqualTo(6), "the same position with two normals is two vertices");
            Assert.That(m.Normals, Is.Not.Null);
            Assert.That(m.Normals[2], Is.EqualTo(1f));
            Assert.That(m.Normals[17], Is.EqualTo(-1f));
        }

        [Test]
        public void TextureCoordinatesAreKeptWhenEveryCornerHasOne()
        {
            ObjModel m = ObjModel.Parse("v 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
            Assert.That(m.Uvs, Is.Not.Null);
            Assert.That(m.Uvs, Is.EqualTo(new[] { 0f, 0f, 1f, 0f, 0f, 1f }));
        }

        [Test]
        public void NegativeIndicesCountBackFromTheEnd()
        {
            ObjModel m = ObjModel.Parse("v 0 0 0\nv 1 0 0\nv 0 1 0\nf -3 -2 -1\n");
            Assert.That(m.Triangles, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void BadFacesAreSkippedAndCounted()
        {
            ObjModel m = ObjModel.Parse("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 9\nf 1 2\nf 1 2 3\nf 0 1 2\n");
            Assert.That(m.Triangles, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(m.SkippedFaces, Is.EqualTo(3));
        }

        [Test]
        public void MaterialsGroupsCommentsAndOddNumbersDoNotBreakIt()
        {
            ObjModel m = ObjModel.Parse("\uFEFFmtllib x.mtl\r\no thing\r\ng part\r\nusemtl red\r\nv 1e0 0.5 -2\r\nv 1 0 0\r\nv 0 1 0\r\ns off\r\nf 1 2 3\r\n");
            Assert.That(m.Triangles.Length, Is.EqualTo(3));
            Assert.That(m.Positions[2], Is.EqualTo(-2f));
            Assert.That(ObjModel.Parse("").Triangles, Is.Empty);
            Assert.That(ObjModel.Parse(null).VertexCount, Is.EqualTo(0));
        }
    }
}
