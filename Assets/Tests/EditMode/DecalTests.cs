using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class DecalTests
    {
        private static readonly Dictionary<string, double> AsItComes = new Dictionary<string, double>();
        private static readonly Vec3 Up = new Vec3(0, 1, 0), Out = new Vec3(0, 0, 1);

        // ---- A surface made by hand ----

        /// <summary>A rectangle that looks along Z, at a height z.</summary>
        private static PartFace Wall(double left, double right, double bottom, double top, double z = 0.0, PartFaceRole role = PartFaceRole.Surface, int owner = -1)
        {
            return new PartFace(new[] { new Vec3(left, bottom, z), new Vec3(right, bottom, z), new Vec3(right, top, z), new Vec3(left, top, z) }, "grey", role, owner);
        }

        private static PartFace Face(params Vec3[] corners) { return new PartFace(corners, "grey"); }

        private static DecalPatch Cut(Decal decal, params PartFace[] faces)
        {
            var shape = new PartShape(faces, new PartSocket[0], new PartPad[0], new PartBlock[0], null);
            var parts = new[] { new PlacedPart(new DesignPart("p1", "test", null, null), shape, DesignPlacement.Identity, faces, 1) };
            return new DecalGround(parts, DesignSurface.Of(parts)).Cut(decal);
        }

        private static Decal Picture(double size, double wide = 1.0, double turn = 0.0, Vec3 at = default(Vec3))
        {
            return new Decal(1, "p1", DecalSource.Picture, "test.png", new DesignSpot(at, Out, Up), size, wide, turn, 0xffffff);
        }

        private static double AreaOf(DecalPatch patch) { return patch.Pieces.Sum(p => Geometry.AreaVector(p.Corners).Length); }
        private static Vec3[] CornersOf(DecalPatch patch) { return patch.Pieces.SelectMany(p => p.Corners).ToArray(); }

        // ---- Cutting ----

        [Test]
        public void ADecalOnAFlatWallIsWhole()
        {
            DecalPatch patch = Cut(Picture(4.0, 2.0), Wall(-10, 10, -10, 10));
            Assert.That(AreaOf(patch), Is.EqualTo(32.0).Within(1e-9));
            DecalPiece piece = patch.Pieces.Single();
            for (int i = 0; i < piece.Corners.Length; i++)
            {
                Assert.That(piece.PicturePoints[i].U, Is.EqualTo(piece.Corners[i].X > 0 ? 1.0 : 0.0).Within(1e-9), "reads from left to right for who looks at it");
                Assert.That(piece.PicturePoints[i].V, Is.EqualTo(piece.Corners[i].Y > 0 ? 1.0 : 0.0).Within(1e-9));
            }
        }

        [Test]
        public void ATurnedDecalKeepsItsSize()
        {
            Assert.That(AreaOf(Cut(Picture(4.0, 2.0, 37.0), Wall(-10, 10, -10, 10))), Is.EqualTo(32.0).Within(1e-9));
        }

        [Test]
        public void ADecalEndsAtTheEdgeOfTheSurface()
        {
            Assert.That(AreaOf(Cut(Picture(4.0), Wall(-10, 1, -10, 10))), Is.EqualTo(12.0).Within(1e-9));
        }

        [Test]
        public void ADecalRunsOnOverTheNextPlateAndLeavesTheGrooveOpen()
        {
            DecalPatch patch = Cut(Picture(4.0), Wall(-10, -0.1, -10, 10), Wall(0.1, 10, -10, 10), Wall(-10, 10, -10, 10, -0.5, PartFaceRole.Floor));
            Assert.That(AreaOf(patch), Is.EqualTo(16.0 - 4.0 * 0.2).Within(1e-9));
            Assert.That(CornersOf(patch).All(c => c.Z == 0.0));
        }

        [Test]
        public void ADecalRunsDownTheSideOfAPlate()
        {
            var side = new PartFace(new[] { new Vec3(1, -10, -0.2), new Vec3(1, 10, -0.2), new Vec3(1, 10, 0), new Vec3(1, -10, 0) }, "grey", PartFaceRole.Side, 0);
            Assert.That(AreaOf(Cut(Picture(4.0), Wall(-10, 1, -10, 10), side)), Is.EqualTo(12.0 + 4.0 * 0.2).Within(1e-9));
        }

        [Test]
        public void ADecalDoesNotShowOnWhatLiesFarBehind()
        {
            DecalPatch patch = Cut(Picture(4.0), Wall(-10, 1, -10, 10), Wall(-10, 10, -10, 10, -1.5));
            Assert.That(CornersOf(patch).All(c => c.Z == 0.0));
        }

        [Test]
        public void ADecalIsNotDoubledWhereOnePlateLiesOnAnother()
        {
            DecalPatch patch = Cut(Picture(4.0), Wall(-10, 10, -10, 10), Wall(-1, 1, -1, 1, 0.1));
            Assert.That(AreaOf(patch), Is.EqualTo(16.0).Within(0.02));
            Assert.That(patch.Pieces.Where(p => p.Corners[0].Z > 0.0).Sum(p => Geometry.AreaVector(p.Corners).Length), Is.EqualTo(4.0).Within(1e-9));
        }

        [Test]
        public void TwoFacesInTheSamePlaceGetThePictureOnce()
        {
            Assert.That(AreaOf(Cut(Picture(4.0), Wall(-10, 10, -10, 10), Wall(-10, 10, -10, 10))), Is.EqualTo(16.0).Within(0.02));
        }

        [Test]
        public void ADecalLeavesOutFacesThatLookAway()
        {
            PartFace steep = Face(new Vec3(0, -10, 0), new Vec3(1, -10, -10), new Vec3(1, 10, -10), new Vec3(0, 10, 0));
            Assert.That(CornersOf(Cut(Picture(4.0), Wall(-10, 0, -10, 10), steep)).All(c => c.Z == 0.0));
        }

        [Test]
        public void TheFrameLiesAroundTheDecal()
        {
            DecalPatch patch = Cut(Picture(4.0), Wall(-10, 10, -10, 10));
            foreach (Vec3 c in patch.Frame().SelectMany(p => p.Corners)) Assert.That(Math.Max(Math.Abs(c.X), Math.Abs(c.Y)), Is.GreaterThan(2.0).And.LessThan(2.5));
            Assert.That(patch.Holds(patch.Pieces[0].Face, new Vec3(1.9, 0, 0)), Is.True);
            Assert.That(patch.Holds(patch.Pieces[0].Face, new Vec3(2.1, 0, 0)), Is.False);
        }

        // ---- On real parts ----

        private static DesignerSession Ball()
        {
            var session = new DesignerSession(new Design("Test", DesignKind.Station));
            session.Add("ball", AsItComes, null);
            return session;
        }

        private static DesignerSession BallAndBeam()
        {
            DesignerSession session = Ball();
            session.Add("pole", AsItComes, new DesignJoint("p1", "right", PartsLibrary.Find("pole").Shape(AsItComes, 0).Sockets[0].Name));
            return session;
        }

        /// <summary>A decal where a line towards the middle of a part meets it.</summary>
        private static Decal On(DesignerSession s, Vec3 from, Vec3 direction, double size, DecalSource source = DecalSource.Mark, string name = "Disc")
        {
            double distance;
            SurfaceFace face = s.Surface.Hit(from, direction, out distance);
            return s.PutDecal(new Decal(0, null, source, name, null, size, 1.0, 0.0, 0xffffff), face, from + direction * distance, from, new Vec3(0, 0, 1));
        }

        private static double DistanceTo(SurfaceFace face, Vec3 p)
        {
            double off = Math.Abs((p - face.Centre).Dot(face.Normal));
            return face.Holds(p) ? off : Enumerable.Range(0, face.Corners.Length).Min(i => Geometry.Distance(p, Geometry.ClosestOnLine(p, face.Corner(i), face.Corner(i + 1))));
        }

        private static readonly Vec3 Aside = new Vec3(-0.45, -0.35, -0.82).Normalized();

        [Test]
        public void ADecalOnABallCoversManyPlatesAndStaysOnThem()
        {
            DesignerSession s = Ball();
            DecalPatch patch = s.TryOut(On(s, -Aside * 500.0, Aside, 90.0));
            Assert.That(patch.Pieces.Select(p => p.Face.Owner ?? p.Face).Distinct().Count(), Is.GreaterThan(6));
            foreach (DecalPiece piece in patch.Pieces)
                foreach (Vec3 c in piece.Corners)
                {
                    Assert.That(Math.Abs((c - piece.Face.Centre).Dot(piece.Face.Normal)), Is.LessThan(1e-6), "it lies on its face");
                    Assert.That(DistanceTo(piece.Face, c), Is.LessThan(1e-6), "and inside it");
                    Assert.That(c.Dot(-Aside), Is.GreaterThan(0.0), "and not on the far side");
                }
        }

        [Test]
        public void TextRunsOnFromOneHullToTheNext()
        {
            var s = new DesignerSession(new Design("Test", DesignKind.Ship));
            s.Add("hull", AsItComes, null);
            Snap next = DesignSnap.Find(s.Bare, "hull", AsItComes, SnapAim.Near(new Vec3(0, 0, 500)));
            s.Add("hull", next.Options, next.Joint);
            Vec3 joint = (s.Parts[0].Placement.At + s.Parts[1].Placement.At) * 0.5;
            var in_ = new Vec3(-1, 0, 0);
            DecalPatch patch = s.TryOut(On(s, joint - in_ * 500.0 + new Vec3(0, 0, 3.0), in_, 6.0, DecalSource.Text, "LONG NAME"));
            CollectionAssert.AreEquivalent(new[] { "p1", "p2" }, patch.Pieces.Select(p => p.Face.Part).Distinct());
        }

        [Test]
        public void ATextIsPutTogetherFromItsLetters()
        {
            Assert.That(DecalSheet.Writable("Ran 7é_b"), Is.EqualTo("RAN 7B"));
            Assert.That(DecalSheet.Writable(new string('a', 99)).Length, Is.EqualTo(DecalSheet.LongestText));
            Assert.That(DecalSheet.IsText("  "), Is.False);
            var text = new Decal(1, "p1", DecalSource.Text, "A B", new DesignSpot(Vec3.Zero, Out, Up), 10.0, 1.0, 0.0, 0);
            DecalPatch patch = Cut(text, Wall(-50, 50, -50, 50));
            Assert.That(patch.Pieces.Count, Is.EqualTo(2), "a space has no picture");
            Assert.That(CornersOf(patch).Max(c => c.X) - CornersOf(patch).Min(c => c.X), Is.EqualTo(text.Width).Within(0.5));
            Assert.That(patch.Pieces[0].Corners.Max(c => c.X), Is.LessThan(patch.Pieces[1].Corners.Min(c => c.X)));
        }

        [Test]
        public void ALineCanBeLongAndStripesAreRepeatedInsteadOfDrawnOut()
        {
            Func<string, double, int> pieces = (mark, wide) => Cut(new Decal(1, "p1", DecalSource.Mark, mark, new DesignSpot(Vec3.Zero, Out, Up), 2.0, wide, 0.0, 0), Wall(-90, 90, -50, 50)).Pieces.Count;
            Assert.That(pieces("Line", 12.0), Is.EqualTo(1));
            Assert.That(pieces("Hazard", 12.0), Is.EqualTo(12));
        }

        private static double CoverOf(DecalPatch patch) { return AreaOf(patch) / (patch.Decal.Width * patch.Decal.Size); }

        private static DesignerSession ExampleShip()
        {
            Design design;
            string problem;
            string path = Path.Combine(UnityEngine.Application.dataPath, "StreamingAssets", "Designs", "ship" + FactionFolder.DesignExtension);
            Assert.That(DesignFile.TryRead(File.ReadAllText(path), out design, out problem), Is.True, problem);
            return new DesignerSession(design);
        }

        [Test]
        public void ADecalPutOnANarrowLedgeGoesOnTheWallBesideIt()
        {
            // The step between two pieces of a hull looks to the front and is far too narrow for a name.
            DesignerSession s = ExampleShip();
            var eye = new Vec3(186, 149, 385);
            SurfaceFace ledge = s.Surface.Faces.Where(f => Surface.IsMain(f) && f.Normal.Z > 0.99 && f.InnerRadius < 1.0 && s.Bare.Part(f.Part).Type == "hull").OrderByDescending(f => f.Area).First();
            Decal name = s.PutDecal(new Decal(0, null, DecalSource.Text, "WANDERER", null, 7.5, 1.0, 0.0, 0xffffff), ledge, ledge.Centre, eye, new Vec3(0, 1, 0));
            Assert.That(CoverOf(s.TryOut(name)), Is.GreaterThan(0.3));
        }

        [TestCase(0.2, -0.9, 0, -1)]
        [TestCase(0.9, 0.3, 1, 0)]
        [TestCase(-0.1, 0.5, 0, 1)]
        public void OnALevelFaceADecalIsUprightForThePlayer(double upX, double upZ, double expectedX, double expectedZ)
        {
            DesignerSession s = Ball();
            SurfaceFace top = s.Surface.Faces.Where(f => Surface.IsMain(f) && f.Normal.Y > 0.99).OrderByDescending(f => f.Area).First();
            Decal name = s.PutDecal(new Decal(0, null, DecalSource.Text, "RAN", null, 5.0, 1.0, 0.0, 0xffffff), top, top.Centre, new Vec3(0, 900, 0), new Vec3(upX, 0.4, upZ));
            Assert.That(name.Spot.Up.Dot(new Vec3(expectedX, 0, expectedZ)), Is.GreaterThan(0.99));
        }

        [Test]
        public void ADecalOnAWideFaceStaysWhereItWasPut()
        {
            DesignerSession s = Ball();
            double distance;
            SurfaceFace plate = s.Surface.Hit(-Aside * 500.0, Aside, out distance);
            Decal decal = On(s, -Aside * 500.0, Aside, 60.0);
            Assert.That(decal.Spot.Out.Dot(plate.Normal), Is.GreaterThan(0.9999));
            Assert.That(Geometry.Distance(decal.Spot.At, -Aside * 500.0 + Aside * distance), Is.LessThan(1e-6));
        }

        [Test]
        public void OnlyDecalsWithSomethingNewInReachAreCutAgain()
        {
            DesignerSession s = BallAndBeam();
            s.AddDecal(On(s, -Aside * 500.0, Aside, 10.0), false);
            Vec3 beam = s.Parts[1].Placement.At;
            s.AddDecal(On(s, beam + new Vec3(0, 0, 500), new Vec3(0, 0, -1), 5.0), false);
            List<DecalPatch> before = s.DecalPatches();
            Assert.That(s.DecalPatches(), Is.EqualTo(before), "nothing changed");
            s.ChangeDecal(s.Decals[0].Id, d => d.WithColour(0xd32a20), false);
            Assert.That(s.DecalPatches()[1], Is.SameAs(before[1]));
            before = s.DecalPatches();
            s.Resize("p2", new Dictionary<string, double> { { "length", 200.0 } });
            Assert.That(s.DecalPatches()[0], Is.SameAs(before[0]), "the beam is far away from this one");
            Assert.That(s.DecalPatches()[1], Is.Not.SameAs(before[1]));
        }

        private static byte[] Pixels(params int[] values) { return Array.ConvertAll(values, v => (byte)v); }

        [Test]
        public void ALargePictureIsHalvedWithoutColourFromWhatCannotBeSeen()
        {
            int wide = 4, high = 2;
            // Left: two solid red pixels above two unseen green ones. Right: four half-seen blue ones.
            byte[] made = DecalPixels.Prepare(Pixels(200, 0, 0, 255, 200, 0, 0, 255, 0, 0, 100, 128, 0, 0, 100, 128,
                                                     0, 255, 0, 0, 0, 255, 0, 0, 0, 0, 100, 128, 0, 0, 100, 128), ref wide, ref high, 2);
            Assert.That(new[] { wide, high }, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(made, Is.EqualTo(Pixels(200, 0, 0, 128, 0, 0, 100, 128)));
        }

        [Test]
        public void UnseenPixelsGetTheMeanColour()
        {
            int wide = 3, high = 1;
            byte[] made = DecalPixels.Prepare(Pixels(100, 0, 0, 255, 0, 50, 0, 255, 255, 255, 255, 0), ref wide, ref high, 8);
            Assert.That(made, Is.EqualTo(Pixels(100, 0, 0, 255, 0, 50, 0, 255, 50, 25, 0, 0)));
            byte[] nothing = DecalPixels.Prepare(new byte[4], ref wide, ref high, 8);
            Assert.That(nothing, Is.EqualTo(new byte[4]));
        }

        [TestCase(2048, 1, 1024, 1)]
        [TestCase(1025, 7, 512, 3)]
        [TestCase(1024, 1024, 1024, 1024)]
        public void EveryShapeOfPictureCanBeMadeSmaller(int wide, int high, int newWide, int newHigh)
        {
            byte[] made = DecalPixels.Prepare(new byte[wide * high * 4], ref wide, ref high, 1024);
            Assert.That(new[] { wide, high, made.Length }, Is.EqualTo(new[] { newWide, newHigh, newWide * newHigh * 4 }));
        }

        // ---- Changing a design ----

        [Test]
        public void DecalsCanBeAddedChangedRemovedAndTakenBack()
        {
            DesignerSession s = BallAndBeam();
            int version = s.Version, id = s.AddDecal(On(s, -Aside * 500.0, Aside, 20.0), false);
            Assert.That(s.Version, Is.EqualTo(version), "the parts need not be made again");
            s.ChangeDecal(id, d => d.WithColour(0xd32a20), false);
            s.RemoveDecal(id, false);
            Assert.That(s.Decals, Is.Empty);
            s.Undo();
            Assert.That(s.Decal(id).Colour, Is.EqualTo(0xd32a20));
            s.Undo();
            Assert.That(s.Decal(id).Colour, Is.EqualTo(0xffffff));
            s.Undo();
            Assert.That(s.Decals, Is.Empty);
            Assert.That(s.Parts.Count, Is.EqualTo(2));
            s.Redo();
            Assert.That(s.Decal(id), Is.Not.Null);
        }

        [Test]
        public void MovingASliderIsOneStep()
        {
            DesignerSession s = Ball();
            int id = s.AddDecal(On(s, -Aside * 500.0, Aside, 20.0), false);
            object slider = new object();
            for (int i = 1; i <= 5; i++) s.ChangeDecal(id, d => d.WithSize(20.0 + i), false, slider);
            s.ChangeDecal(id, d => d.WithSize(40.0), false, new object());
            Assert.That(s.DecalPatches().Single().Decal.Size, Is.EqualTo(40.0));
            s.Undo();
            Assert.That(s.Decal(id).Size, Is.EqualTo(25.0));
            s.Undo();
            Assert.That(s.Decal(id).Size, Is.EqualTo(20.0));
        }

        [Test]
        public void ADecalIsFoundByClickingOnIt()
        {
            DesignerSession s = Ball();
            int below = s.AddDecal(On(s, -Aside * 500.0, Aside, 40.0), false), above = s.AddDecal(On(s, -Aside * 500.0, Aside, 10.0), false);
            Func<Vec3, Decal> at = from =>
            {
                double distance;
                SurfaceFace face = s.Surface.Hit(from, Aside, out distance);
                return s.DecalAt(face, from + Aside * distance);
            };
            Assert.That(at(-Aside * 500.0).Id, Is.EqualTo(above));
            Vec3 up = Geometry.Cross(Aside, Geometry.Cross(Up, Aside)).Normalized();
            Assert.That(at(-Aside * 500.0 + up * 12.0).Id, Is.EqualTo(below));
            Assert.That(at(-Aside * 500.0 + up * 40.0), Is.Null);
        }

        [Test]
        public void ADecalGoesWhenItsPartIsRemovedAndComesBackWithIt()
        {
            DesignerSession s = BallAndBeam();
            s.AddDecal(On(s, s.Parts[1].Placement.At + new Vec3(0, 0, 500), new Vec3(0, 0, -1), 10.0), false);
            Assert.That(s.Decals.Single().Part, Is.EqualTo("p2"));
            s.Remove("p2");
            Assert.That(s.Decals, Is.Empty);
            s.Undo();
            Assert.That(s.Decals.Count, Is.EqualTo(1));
        }

        [Test]
        public void ADecalStaysOnAPartThatIsResizedAndMovesAlongWithOneThatIsPushed()
        {
            DesignerSession s = BallAndBeam();
            s.AddDecal(On(s, -Aside * 500.0, Aside, 15.0), false);
            s.AddDecal(On(s, s.Parts[1].Placement.At + new Vec3(0, 0, 500), new Vec3(0, 0, -1), 10.0), false);
            Decal onBeam = s.Decals[1];
            s.Resize("p1", new Dictionary<string, double> { { "size", 300.0 } });
            Assert.That(s.Decals[1], Is.SameAs(onBeam), "in the axes of its part it did not move");
            foreach (DecalPatch patch in s.DecalPatches()) Assert.That(patch.Pieces, Is.Not.Empty);
            Vec3 now = s.Decals[0].Spot.At;
            Assert.That(now.Normalized().Dot(-Aside), Is.GreaterThan(0.97), "still on the same side of the ball");
            Assert.That(s.Surface.Faces.Min(f => DistanceTo(f, now)), Is.LessThan(1e-6), "and on its surface");
        }

        // ---- Left and right ----

        /// <summary>Which way a decal reads, in the design: from its left to its right.</summary>
        private static Vec3 Reading(DesignerSession s, Decal decal) { return s.Parts.First(p => p.Part.Id == decal.Part).Placement.Of(decal.Placement).X; }
        private static Vec3 Middle(DesignerSession s, Decal decal) { return s.Parts.First(p => p.Part.Id == decal.Part).Placement.Point(decal.Spot.At); }
        private static Vec3 InMirror(Vec3 v) { return new Vec3(-v.X, v.Y, v.Z); }

        [Test]
        public void AMirroredPartGetsTheDecalsAndTheTextCanStillBeRead()
        {
            DesignerSession s = BallAndBeam();
            Decal name = On(s, s.Parts[1].Placement.At + new Vec3(8, 0, 500), new Vec3(0, 0, -1), 10.0, DecalSource.Text, "RAN").WithTurn(30.0);
            s.AddDecal(name, false);
            Assert.That(s.Mirror("p2"), Is.True);
            Decal first = s.Decals[0], copy = s.Decals[1];
            Assert.That(copy.Part, Is.EqualTo("p3"));
            Assert.That(Geometry.Distance(Middle(s, copy), InMirror(Middle(s, first))), Is.LessThan(1e-6));
            // In a mirror a text would read the other way round. This one does not.
            Assert.That(Geometry.Distance(Reading(s, copy), -InMirror(Reading(s, first))), Is.LessThan(1e-6));
            Assert.That(AreaOf(s.DecalPatches()[1]), Is.EqualTo(AreaOf(s.DecalPatches()[0])).Within(0.01 * AreaOf(s.DecalPatches()[0])));
        }

        [Test]
        public void BothSidesPlacesATwinThatIsChangedAndRemovedToo()
        {
            DesignerSession s = Ball();
            int id = s.AddDecal(On(s, -Aside * 500.0, Aside, 20.0, DecalSource.Mark, "Hazard"), true);
            Assert.That(s.Decals.Count, Is.EqualTo(2));
            Assert.That(s.Decals[1].Flipped, Is.Not.EqualTo(s.Decals[0].Flipped), "stripes lean the other way in a mirror");
            s.ChangeDecal(id, d => d.WithSize(30.0).WithTurn(20.0), true);
            Assert.That(s.Decals[1].Size, Is.EqualTo(30.0));
            Assert.That(s.Decals[1].Turn, Is.EqualTo(-20.0).Within(1e-9));
            Assert.That(s.MirrorDecal(id), Is.False, "there is one already");
            s.RemoveDecal(id, true);
            Assert.That(s.Decals, Is.Empty);
            s.Undo();
            Assert.That(s.Decals.Count, Is.EqualTo(2));
        }

        [Test]
        public void ADecalInTheMiddleHasNoTwin()
        {
            DesignerSession s = Ball();
            s.AddDecal(On(s, new Vec3(0, 60, 500), new Vec3(0, 0, -1), 20.0), true);
            Assert.That(s.Decals.Count, Is.EqualTo(1));
        }

        // ---- Triangles ----

        [Test]
        public void ADecalLiesAboveThePaintAndOnTopOfAnEarlierOne()
        {
            DesignerSession s = Ball();
            s.AddDecal(On(s, -Aside * 500.0, Aside, 40.0), false);
            s.AddDecal(On(s, -Aside * 500.0, Aside, 10.0, DecalSource.Picture, "logo.png"), false);
            List<DecalLayer> layers = DecalMesh.Build(s.Design, s.Parts, s.Surface)["p1"];
            Assert.That(layers.Select(l => l.Storey), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(layers.Select(l => l.Picture), Is.EqualTo(new[] { null, "logo.png" }));
            foreach (DecalLayer layer in layers)
            {
                Assert.That(layer.Shape.Triangles.Count, Is.GreaterThan(0));
                Vec3 p = layer.Shape.Places[0], n = layer.Shape.Normals[0];
                Assert.That(s.Surface.Faces.Any(f => f.Normal.Dot(n) > 0.9999 && Math.Abs((p - f.Centre).Dot(n) - 0.1) < 1e-6 && DistanceTo(f, p) < 0.11));
            }
        }

        // ---- Files ----

        [Test]
        public void DecalsSurviveAFile()
        {
            DesignerSession s = Ball();
            s.AddDecal(On(s, -Aside * 500.0, Aside, 20.0, DecalSource.Mark, "Hazard").WithTurn(12.5).WithColour(0x00ff7f), true);
            s.AddDecal(On(s, -Aside * 500.0, Aside, 5.0, DecalSource.Text, "RAN 7"), false);
            s.AddDecal(On(s, -Aside * 500.0, Aside, 5.0, DecalSource.Picture, "my logo.PNG"), false);
            string text = DesignFile.Write(s.Design), problem;
            Design read;
            Assert.That(DesignFile.TryRead(text, out read, out problem), Is.True, problem);
            Assert.That(read.Decals.Count, Is.EqualTo(4));
            Assert.That(DesignFile.Write(read), Is.EqualTo(text));
        }

        private const string OnePart = "{\"version\":1,\"kind\":\"station\",\"parts\":[{\"id\":\"p1\",\"type\":\"ball\",\"at\":null}]";
        private const string Sound = "{\"part\":\"p1\",\"kind\":\"mark\",\"name\":\"Arrow\",\"at\":[0,0,100],\"out\":[0,0,1],\"up\":[0,1,0],\"size\":20,\"wide\":1,\"turn\":0,\"colour\":\"#ffffff\"}";

        [TestCase("")]
        [TestCase(",\"decals\":[]")]
        [TestCase(",\"decals\":[" + Sound + "]")]
        public void AFileWithSoundOrNoDecalsIsRead(string decals)
        {
            Design design;
            string problem;
            Assert.That(DesignFile.TryRead(OnePart + decals + "}", out design, out problem), Is.True, problem);
        }

        [TestCase("\"p1\"", "\"p9\"")]
        [TestCase("mark", "cake")]
        [TestCase("Arrow", "Teapot")]
        [TestCase("\"kind\":\"mark\",\"name\":\"Arrow\"", "\"kind\":\"picture\",\"name\":\"../../logo.png\"")]
        [TestCase("\"kind\":\"mark\",\"name\":\"Arrow\"", "\"kind\":\"picture\",\"name\":\"logo.exe\"")]
        [TestCase("\"kind\":\"mark\",\"name\":\"Arrow\"", "\"kind\":\"text\",\"name\":\"\"")]
        [TestCase("[0,0,100]", "[0,0]")]
        [TestCase("[0,0,100]", "[0,0,1e300]")]
        [TestCase("[0,0,1]", "[0,0,0]")]
        [TestCase("\"size\":20", "\"size\":1e9")]
        [TestCase("\"size\":20", "\"size\":\"big\"")]
        [TestCase("\"turn\":0", "\"turn\":1e200")]
        [TestCase("#ffffff", "white")]
        public void ADamagedDecalIsRefusedWithAReason(string sound, string damaged)
        {
            Assert.That(Sound, Does.Contain(sound));
            Design design;
            string problem;
            Assert.That(DesignFile.TryRead(OnePart + ",\"decals\":[" + Sound.Replace(sound, damaged) + "]}", out design, out problem), Is.False);
            Assert.That(problem, Does.Contain("Decal 1"));
        }

        [Test]
        public void TooManyDecalsAreRefused()
        {
            Design design;
            string problem;
            Assert.That(DesignFile.TryRead(OnePart + ",\"decals\":[" + string.Join(",", Enumerable.Repeat(Sound, DecalSteps.MostDecals + 1)) + "]}", out design, out problem), Is.False);
            DesignerSession s = Ball();
            Decal decal = On(s, -Aside * 500.0, Aside, 5.0);
            for (int i = 0; i < DecalSteps.MostDecals; i++) Assert.That(s.AddDecal(decal, false), Is.Not.Zero);
            Assert.That(s.AddDecal(decal, false), Is.Zero);
        }

        // ---- Pictures of the player ----

        // A picture of 2 by 1 pixels.
        private static byte[] SmallPicture() { return Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAADklEQVR4nGP4z8AAQv8BD/kD/YURmXYAAAAASUVORK5CYII="); }

        [Test]
        public void ASoundPictureIsAccepted() { Assert.That(DecalPictureFile.ProblemWith(SmallPicture()), Is.Null); }

        [Test]
        public void ADamagedPictureIsRefusedWhereverTheDamageIs()
        {
            for (int i = 0; i < SmallPicture().Length; i++)
            {
                byte[] file = SmallPicture();
                file[i] ^= 0x41;
                Assert.That(DecalPictureFile.ProblemWith(file), Is.Not.Null, "byte " + i);
                Assert.That(DecalPictureFile.ProblemWith(SmallPicture().Take(i).ToArray()), Is.Not.Null, "cut off at " + i);
            }
        }

        [Test]
        public void APictureThatIsTooLargeIsRefusedBeforeItIsOpened()
        {
            Assert.That(DecalPictureFile.ProblemWith(new byte[DecalPictureFile.MostBytes + 1]), Does.Contain("MB"));
            // The size of this one is set to 60000 by 60000 pixels, with the checksum that goes with it.
            byte[] huge = SmallPicture();
            new byte[] { 0, 0, 0xEA, 0x60, 0, 0, 0xEA, 0x60 }.CopyTo(huge, 16);
            uint check = 0xFFFFFFFF;
            for (int i = 12; i < 29; i++)
            {
                check ^= huge[i];
                for (int bit = 0; bit < 8; bit++) check = (check & 1) != 0 ? 0xEDB88320 ^ check >> 1 : check >> 1;
            }
            check = ~check;
            new[] { (byte)(check >> 24), (byte)(check >> 16), (byte)(check >> 8), (byte)check }.CopyTo(huge, 29);
            Assert.That(DecalPictureFile.ProblemWith(huge), Does.Contain("pixels"));
        }

        [TestCase("logo.png", true)]
        [TestCase("My Logo 2.PNG", true)]
        [TestCase("logo.jpg", false)]
        [TestCase("../logo.png", false)]
        [TestCase("a/b.png", false)]
        [TestCase(".png", false)]
        [TestCase("nul.png", false)]
        [TestCase(null, false)]
        public void OnlyPlainNamesOfPngFilesArePictures(string name, bool expected) { Assert.That(DecalPictureFile.IsName(name), Is.EqualTo(expected)); }

        [Test]
        public void ThePicturesAreInTheFolderOfTheFaction()
        {
            string folder = FactionFolder.DecalsPathFor("/data", " Ran Trade ");
            Assert.That(folder, Is.EqualTo(Path.Combine("/data", "Mods", "Ran Trade", "Decals")));
            Assert.That(FactionFolder.DecalsPathOfDesign(Path.Combine("/data", "Mods", "Ran Trade", "Ships", "Ran", "ship.design")), Is.EqualTo(Path.GetFullPath(folder)));
            Assert.That(FactionFolder.DecalsPathFor("/data", "../x"), Is.Null);
        }
    }
}
