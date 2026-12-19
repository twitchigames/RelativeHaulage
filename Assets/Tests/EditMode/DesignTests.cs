using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace RelativisticTrader.Core.Tests
{
    public class DesignTests
    {
        private static readonly Dictionary<string, double> NoOptions = new Dictionary<string, double>();

        private static IEnumerable<string> PartIds { get { return PartsLibrary.All.Select(t => t.Id); } }

        private static IEnumerable<TestCaseData> PartsAtLevels
        {
            get { return from id in PartIds from level in Enumerable.Range(0, PartsLibrary.Levels) select new TestCaseData(id, level); }
        }

        private static Dictionary<string, double> Options(params (string key, double value)[] given) { return given.ToDictionary(o => o.key, o => o.value); }

        /// <summary>The starting sizes, the smallest and the largest. A shape has to be sound at all of them.</summary>
        private static IEnumerable<Dictionary<string, double>> SizesOf(PartType type)
        {
            yield return type.Complete(null);
            yield return type.Options.ToDictionary(o => o.Key, o => o.Min);
            yield return type.Options.ToDictionary(o => o.Key, o => o.Max);
        }

        private static double SizeOf(PartShape shape) { return shape.Faces.SelectMany(f => f.Corners).Max(c => c.Length); }

        private static Design One(string type, params (string, double)[] options)
        {
            return DesignSteps.Add(new Design("Test", DesignKind.Station), type, Options(options), null);
        }

        private static Vec3 PlaceOf(Design design, string part, string socket)
        {
            return DesignSteps.OpenSockets(design).Single(s => s.Part == part && s.Socket.Name == socket).Placement.At;
        }

        /// <summary>Puts a part on a socket in the way that snapping proposes.</summary>
        private static Design Attach(Design design, string type, string part, string socket, params (string, double)[] options)
        {
            Snap snap = DesignSnap.Find(design, type, Options(options), SnapAim.Near(PlaceOf(design, part, socket)));
            return DesignSteps.Add(design, type, snap.Options, snap.Joint);
        }

        private static void AssertSame(Vec3 a, Vec3 b, double tolerance, string what = "") { Assert.That((a - b).Length, Is.LessThan(tolerance), what + " " + a + " and " + b); }

        // ---- The shapes ----

        [TestCaseSource(nameof(PartsAtLevels))]
        public void FacesAreFlatConvexAndNotEmpty(string id, int level)
        {
            PartType type = PartsLibrary.Find(id);
            foreach (Dictionary<string, double> options in SizesOf(type))
            {
                PartShape shape = type.Shape(options, level);
                double size = SizeOf(shape);
                foreach (PartFace f in shape.Faces)
                {
                    string where = id + " " + f.Material + " at " + f.Centre;
                    Assert.That(PartsMaterials.Find(f.Material), Is.Not.Null, where);
                    Vec3 normal = f.Normal, centre = f.Centre;
                    Assert.That(Geometry.AreaVector(f.Corners).Length, Is.GreaterThan(size * size * 1e-9), where);
                    for (int i = 0; i < f.Corners.Length; i++)
                    {
                        Vec3 a = f.Corners[i], b = f.Corners[(i + 1) % f.Corners.Length], c = f.Corners[(i + 2) % f.Corners.Length];
                        Assert.That(Math.Abs((a - centre).Dot(normal)), Is.LessThan(size * 1e-6), "bent: " + where);
                        Assert.That(Geometry.Cross((b - a).Normalized(), (c - b).Normalized()).Dot(normal), Is.GreaterThan(1e-4), "not convex: " + where);
                    }
                }
            }
        }

        [TestCaseSource(nameof(PartsAtLevels))]
        public void SidesBelongToAPlateAndShareAnEdgeWithIt(string id, int level)
        {
            PartShape shape = PartsLibrary.Find(id).Shape(NoOptions, level);
            foreach (PartFace side in shape.Faces)
            {
                Assert.That(side.Owner >= 0, Is.EqualTo(side.Role == PartFaceRole.Side));
                if (side.Role != PartFaceRole.Side) continue;
                PartFace plate = shape.Faces[side.Owner];
                Assert.That(plate.Role, Is.EqualTo(PartFaceRole.Surface));
                Assert.That(side.Corners.Count(c => plate.Corners.Any(p => p.X == c.X && p.Y == c.Y && p.Z == c.Z)), Is.EqualTo(2), "the corners must be exactly the same");
            }
        }

        [TestCaseSource(nameof(PartsAtLevels))]
        public void NoTwoFacesLieInTheSamePlace(string id, int level)
        {
            PartShape shape = PartsLibrary.Find(id).Shape(NoOptions, level);
            double size = SizeOf(shape);
            var seen = new Dictionary<(long, long, long), List<PartFace>>();
            foreach (PartFace f in shape.Faces)
            {
                Vec3 c = f.Centre / (size * 1e-4);
                var key = ((long)Math.Round(c.X), (long)Math.Round(c.Y), (long)Math.Round(c.Z));
                List<PartFace> here;
                if (!seen.TryGetValue(key, out here)) seen[key] = here = new List<PartFace>();
                Assert.That(here.Any(o => Math.Abs(o.Normal.Dot(f.Normal)) > 0.999), Is.False, id + " " + f.Material + " at " + f.Centre);
                here.Add(f);
            }
        }

        /// <summary>
        /// Looks at the part from many sides. Wherever one looks, the closest face has to show its outside. If not, there is a
        /// hole or a face is the wrong way round. At the lower levels plates float just above their floor, and then the game,
        /// which does not draw the inside of a face, shows the floor.
        /// </summary>
        [TestCaseSource(nameof(PartsAtLevels))]
        public void NothingShowsItsInside(string id, int level)
        {
            PartType type = PartsLibrary.Find(id);
            foreach (Dictionary<string, double> options in SizesOf(type))
            {
                PartShape shape = type.Shape(options, level);
                double size = SizeOf(shape), depth = 1e-6 * size;
                var random = new System.Random(7);
                Func<Vec3> anyWay = () =>
                {
                    Vec3 v;
                    do v = new Vec3(random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1); while (v.SqrLength > 1 || v.SqrLength < 0.01);
                    return v;
                };
                for (int i = 0; i < 250; i++)
                {
                    Vec3 target = shape.Faces[random.Next(shape.Faces.Count)].Centre + anyWay() * (size * 0.03), eye = anyWay().Normalized() * (size * 3), way = (target - eye).Normalized();
                    double front = double.PositiveInfinity, back = double.PositiveInfinity;
                    PartFace wrong = null;
                    foreach (PartFace f in shape.Faces)
                    {
                        double at, facing;
                        if (!Hits(f, eye, way, out at, out facing)) continue;
                        if (facing < 0) front = Math.Min(front, at);
                        else if (at < back) { back = at; wrong = f; }
                    }
                    if (back < front - depth && !(level > 0 && Floats(wrong, shape, size))) Assert.That(front, Is.LessThan(back + depth), id + ": the inside shows of " + wrong.Material + " " + wrong.Role + " at " + wrong.Centre + " seen from " + eye);
                }
            }
        }

        private static bool Floats(PartFace plate, PartShape shape, double size)
        {
            Vec3 normal = plate.Normal, centre = plate.Centre;
            return shape.Faces.Any(f => f != plate && f.Normal.Dot(normal) > 0.9 && (f.Centre - centre).Dot(normal) < 0 && (f.Centre - centre).Dot(normal) > -0.12 * size
                                        && (f.Centre - centre).Length < 0.3 * size);
        }

        private static bool Hits(PartFace f, Vec3 eye, Vec3 way, out double at, out double facing)
        {
            Vec3 normal = f.Normal;
            facing = normal.Dot(way);
            at = Math.Abs(facing) < 1e-9 ? -1 : (f.Corners[0] - eye).Dot(normal) / facing;
            if (at <= 0) return false;
            Vec3 p = eye + way * at;
            for (int i = 0; i < f.Corners.Length; i++)
                if (Geometry.Cross(f.Corners[(i + 1) % f.Corners.Length] - f.Corners[i], p - f.Corners[i]).Dot(normal) < 0) return false;
            return true;
        }

        [TestCaseSource(nameof(PartIds))]
        public void SocketsLieOnTheirFaceAndLookOutward(string id)
        {
            PartType type = PartsLibrary.Find(id);
            foreach (Dictionary<string, double> options in SizesOf(type))
            {
                PartShape first = type.Shape(options, 0);
                for (int level = 0; level < PartsLibrary.Levels; level++)
                {
                    PartShape shape = type.Shape(options, level);
                    Assert.That(shape.Sockets.Select(s => s.Name).Distinct().Count(), Is.EqualTo(shape.Sockets.Count));
                    Assert.That(shape.Sockets.Count, Is.EqualTo(first.Sockets.Count));
                    Assert.That(shape.Turns, Is.EqualTo(first.Turns));
                    foreach (PartSocket s in shape.Sockets)
                    {
                        PartFace face = shape.Faces.Single(f => f.Socket == s.Name);
                        double near = SizeOf(shape) * 1e-9;
                        AssertSame(face.Centre, s.At, near, id + " " + s.Name);
                        AssertSame(face.Normal, s.Out, 1e-9, id + " " + s.Name);
                        AssertSame(first.Socket(s.Name).At, s.At, near, id + " " + s.Name);
                        Assert.That(Math.Abs(s.Up.Dot(s.Out)), Is.LessThan(1e-9));
                        Assert.That(s.Up.Length, Is.EqualTo(1.0).Within(1e-9));
                        Assert.That(s.Out.Dot(s.At), Is.GreaterThanOrEqualTo(-near), "a socket looks away from the middle");
                    }
                }
            }
        }

        [TestCaseSource(nameof(PartIds))]
        public void EveryPartHasAMiddlePlane(string id)
        {
            // Mirroring a branch depends on it.
            PartShape shape = PartsLibrary.Find(id).Shape(NoOptions, 2);
            Assert.That(DesignSnap.IsSymmetric(shape, new Vec3(1, 0, 0)) || DesignSnap.IsSymmetric(shape, new Vec3(0, 1, 0)) || DesignSnap.IsSymmetric(shape, new Vec3(0, 0, 1)));
        }

        [Test]
        public void TheBallHasTheRightTiles([Values(2, 4, 6, 8)] int n)
        {
            PartsOutline.Tile[] tiles = PartsOutline.Ball(n);
            Assert.That(tiles.Length, Is.EqualTo(10 * n * n + 2));
            Assert.That(tiles.Count(t => t.Corners.Length == 5), Is.EqualTo(12));
            Assert.That(tiles.Count(t => t.Corners.Length == 6), Is.EqualTo(tiles.Length - 12));
        }

        [Test]
        public void LowerLevelsAreLighter()
        {
            int[] total = new int[PartsLibrary.Levels];
            foreach (PartType type in PartsLibrary.All)
                for (int level = 0; level < total.Length; level++) total[level] += type.Shape(NoOptions, level).TriangleCount;
            // Twelve parts of the average kind have to stay under the limits of one station.
            double stations = PartsLibrary.All.Count / 12.0;
            Assert.That(total[0], Is.LessThan(100000 * stations));
            Assert.That(total[1], Is.LessThan(25000 * stations));
            Assert.That(total[2], Is.LessThan(5500 * stations));
        }

        // ---- Building a design ----

        [Test]
        public void EveryPartSnapsFaceToFaceOnEverySocket([ValueSource(nameof(PartIds))] string child)
        {
            foreach (PartType parent in PartsLibrary.All)
            {
                Design design = DesignSteps.Add(new Design("Test", DesignKind.Station), parent.Id, NoOptions, null);
                foreach (OpenSocket open in DesignSteps.OpenSockets(design))
                {
                    Snap snap = DesignSnap.Find(design, child, NoOptions, SnapAim.Near(open.Placement.At));
                    Assert.That(snap.Joint.Socket, Is.EqualTo(open.Socket.Name));
                    Design joined = DesignSteps.Add(design, child, snap.Options, snap.Joint);
                    PartSocket own = PartsLibrary.Find(child).Shape(snap.Options, 2).Socket(snap.Joint.Own);
                    DesignPlacement place = DesignSteps.Placements(joined)["p2"];
                    AssertSame(place.Point(own.At), open.Placement.At, 1e-6);
                    AssertSame(place.Direction(own.Out), -open.Placement.Z, 1e-9);
                    AssertSame(place.At, snap.Placement.At, 1e-9);
                    Assert.That(DesignSteps.OpenSockets(joined).Any(s => s.Part == "p1" && s.Socket.Name == open.Socket.Name), Is.False);
                }
            }
        }

        [Test]
        public void ASnappedPartStaysUprightAndFitsTheSocket()
        {
            Design ball = One("ball", ("size", 200), ("joint", 60));
            Snap snap = DesignSnap.Find(ball, "deck", NoOptions, SnapAim.Near(PlaceOf(ball, "p1", "right")));
            Assert.That(snap.Joint.Own, Is.EqualTo("arm"));
            Assert.That(snap.Options["joint"], Is.EqualTo(60));
            AssertSame(snap.Placement.Y, new Vec3(0, 1, 0), 1e-9, "the pad looks up");
            Assert.That(snap.Collides, Is.False);
            Assert.That(DesignSnap.Find(ball, "deck", NoOptions, SnapAim.Near(PlaceOf(ball, "p1", "top"))).Joint.Own, Is.EqualTo("under"));
        }

        [Test]
        public void ARayFindsTheSocketItPointsAtOnTheNearSide()
        {
            Design ball = One("ball");
            Snap snap = DesignSnap.Find(ball, "pole", NoOptions, SnapAim.Along(new Vec3(0, 0, 1000), new Vec3(0, 0, -1)));
            Assert.That(snap.Joint.Socket, Is.EqualTo("front"));   // and not "back", which lies behind it on the same line
            Vec3 right = PlaceOf(ball, "p1", "right"), eye = new Vec3(800, 300, 500);
            Assert.That(DesignSnap.Find(ball, "pole", NoOptions, SnapAim.Along(eye, right - eye)).Joint.Socket, Is.EqualTo("right"));
            Assert.That(DesignSnap.Find(ball, "pole", NoOptions, SnapAim.Along(eye, eye - right)), Is.Null);
        }

        [Test]
        public void TheFirstPartStandsInTheMiddle()
        {
            Snap snap = DesignSnap.Find(new Design("Test", DesignKind.Ship), "hull", NoOptions, SnapAim.Near(new Vec3(5, 5, 5)));
            Assert.That(snap.Joint, Is.Null);
            AssertSame(snap.Placement.At, Vec3.Zero, 1e-12);
        }

        [Test]
        public void ResizingAParentMovesItsChildrenAlong()
        {
            Design design = Attach(Attach(One("ball"), "pole", "p1", "right"), "deck", "p2", "end");
            double before = DesignSteps.Placements(design)["p3"].At.X;
            Design longer = DesignSteps.Change(design, "p2", Options(("length", 500), ("joint", 48)));
            Assert.That(DesignSteps.Placements(longer)["p3"].At.X, Is.EqualTo(before + 200).Within(1e-6));
            Assert.That(DesignSteps.Placements(design)["p3"].At.X, Is.EqualTo(before), "the old design is untouched");
        }

        [Test]
        public void TurningGoesRoundInSteps()
        {
            Design design = Attach(One("ball"), "deck", "p1", "right");
            DesignPlacement before = DesignSteps.Placements(design)["p2"];
            AssertSame(DesignSteps.Placements(DesignSteps.Turn(design, "p2", 8))["p2"].Y, before.Y, 1e-9);
            Assert.That(DesignSteps.Placements(DesignSteps.Turn(design, "p2", 2))["p2"].Y.Dot(before.Y), Is.EqualTo(0).Within(1e-9));
            Assert.That(DesignSteps.Turn(design, "p2", -1).Part("p2").At.Turn, Is.InRange(0, 7));
        }

        [Test]
        public void RemovingTakesTheBranchAndNeverReusesAnId()
        {
            Design design = Attach(Attach(Attach(One("ball"), "pole", "p1", "right"), "ball", "p2", "end"), "deck", "p1", "left");
            Design less = DesignSteps.Remove(design, "p2");
            Assert.That(less.Parts.Select(p => p.Id), Is.EqualTo(new[] { "p1", "p4" }));
            Design again = DesignSteps.Remove(less, "p4");
            Assert.That(Attach(again, "deck", "p1", "left").Parts[1].Id, Is.EqualTo("p5"));
            Assert.That(DesignSteps.Remove(design, "p1").Parts, Is.Empty);
        }

        [Test]
        public void WrongStepsAreRefused()
        {
            Design design = Attach(One("ball"), "pole", "p1", "right");
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(design, "pole", NoOptions, new DesignJoint("p1", "right", "start")), "taken");
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(design, "pole", NoOptions, new DesignJoint("p1", "nowhere", "start")));
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(design, "pole", NoOptions, null));
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(design, "teapot", NoOptions, new DesignJoint("p1", "left", "start")));
            Assert.Throws<ArgumentException>(() => DesignSteps.Remove(design, "p9"));
        }

        /// <summary>Every face of the design must have a twin on the other side.</summary>
        private static void AssertSymmetricInX(Design design)
        {
            var middles = DesignSteps.Build(design, 2).SelectMany(p => p.Faces.Select(f => p.Placement.Point(f.Centre))).ToList();
            foreach (Vec3 m in middles) Assert.That(middles.Any(o => (o - new Vec3(-m.X, m.Y, m.Z)).Length < 0.02), "nothing mirrors " + m);
        }

        [Test]
        public void MirroringCopiesAWholeBranchToTheOtherSide()
        {
            Design design = Attach(Attach(Attach(Attach(One("ball"), "pole", "p1", "right"), "ball", "p2", "end", ("size", 120)), "deck", "p3", "front"), "dish", "p3", "top");
            Design both = DesignSnap.Mirror(design, "p2");
            Assert.That(both.Parts.Count, Is.EqualTo(9));
            AssertSymmetricInX(both);
            Assert.That(DesignSnap.Mirror(both, "p2"), Is.SameAs(both), "the other side is taken now");
        }

        [Test]
        public void MirroredWingsBothSweepBack()
        {
            Design design = Attach(Attach(One("hull"), "wing", "p1", "right"), "tank", "p2", "tip", ("size", 14), ("length", 40));
            Design both = DesignSnap.Mirror(design, "p2");
            Assert.That(both.Parts.Count, Is.EqualTo(5));
            AssertSame(DesignSteps.Placements(both)["p4"].Z, new Vec3(0, 0, 1), 1e-9);
            AssertSymmetricInX(both);
        }

        [Test]
        public void OverlapsAreFoundButTouchingIsFine()
        {
            Design design = Attach(Attach(One("ball"), "pole", "p1", "right", ("length", 50)), "pole", "p1", "top");
            Assert.That(DesignSteps.Overlaps(design), Is.Empty);
            Design huge = Attach(design, "ball", "p2", "right", ("size", 600));
            Assert.That(DesignSteps.Overlaps(huge), Is.Not.Empty);
            Assert.That(DesignSnap.Find(design, "ball", Options(("size", 600)), SnapAim.Near(PlaceOf(design, "p2", "right"))).Collides, Is.True);
        }

        // ---- What is drawn and what is saved ----

        [Test]
        public void FacesInsideAJointAreLeftOut()
        {
            Design design = Attach(One("ball"), "pole", "p1", "right");
            for (int level = 0; level < PartsLibrary.Levels; level++)
            {
                List<PlacedPart> built = DesignSteps.Build(design, level);
                Assert.That(built[0].Faces.Any(f => f.Socket == "right"), Is.False);
                Assert.That(built[1].Faces.Count, Is.EqualTo(built[1].Shape.Faces.Count - 1));
                foreach (PlacedPart p in built)
                    foreach (PartFace f in p.Faces.Where(f => f.Role == PartFaceRole.Side))
                        Assert.That(p.Faces[f.Owner].Corners.Intersect(f.Corners).Count(), Is.EqualTo(2), "a side keeps its own plate");
            }
            // A thin joint on a wide one leaves the rim of the wide one in sight.
            Design thin = DesignSteps.Add(One("ball", ("joint", 60)), "pole", Options(("joint", 20)), new DesignJoint("p1", "right", "start"));
            Assert.That(DesignSteps.Build(thin, 0)[0].Faces.Any(f => f.Socket == "right"), Is.True);
            Assert.That(DesignSteps.Build(thin, 0)[1].Faces.Any(f => f.Socket == "start"), Is.False);
        }

        [Test]
        public void NodesAreNamedTheWayTheGameReadsThem()
        {
            Design design = Attach(Attach(Attach(One("ball"), "ring", "p1", "top"), "deck", "p1", "right"), "deck", "p1", "left");
            List<PlacedPart> built = DesignSteps.Build(design, 0);
            Assert.That(built.Select(p => p.NodeName), Is.EqualTo(new[] { "p1", "ROT_Y_p2", "p3", "p4" }));
            Assert.That(new[] { built[2].PadName(0), built[3].PadName(0) }, Is.EqualTo(new[] { "SOCKET_pad_1", "SOCKET_pad_2" }));
            AssertSame(built[2].Placement.Direction(built[2].Shape.Pads[0].Out), new Vec3(0, 1, 0), 1e-9);
        }

        [Test]
        public void SavingAndReadingGivesTheSameDesign()
        {
            Design design = Attach(Attach(One("ball", ("size", 250)), "pole", "p1", "right"), "ring", "p1", "top")
                .WithPaint(new Dictionary<string, object> { { "p1", "black" } }).WithName("Ran \"Trade\"");
            design = DesignSteps.Remove(design, "p3");
            string text = DesignFile.Write(design), problem;
            Design read;
            Assert.That(DesignFile.TryRead(text, out read, out problem), Is.True, problem);
            Assert.That(DesignFile.Write(read), Is.EqualTo(text));
            Assert.That(read.LastNumber, Is.EqualTo(3));
            Assert.That(read.Paint["p1"], Is.EqualTo("black"));
        }

        [TestCase("nonsense")]
        [TestCase("{}")]
        [TestCase("{\"version\":2,\"kind\":\"station\",\"parts\":[]}")]
        [TestCase("{\"version\":1,\"kind\":\"cake\",\"parts\":[]}")]
        [TestCase("{\"version\":1,\"kind\":\"station\",\"parts\":[{\"id\":\"p1\",\"type\":\"teapot\",\"at\":null}]}")]
        [TestCase("{\"version\":1,\"kind\":\"station\",\"parts\":[{\"id\":\"p1\",\"type\":\"ball\",\"at\":{\"part\":\"p1\",\"socket\":\"left\",\"own\":\"right\"}}]}")]
        [TestCase("{\"version\":1,\"kind\":\"station\",\"parts\":[{\"id\":\"p1\",\"type\":\"ball\"},{\"id\":\"p2\",\"type\":\"ball\",\"at\":{\"part\":\"p1\"}}]}")]
        [TestCase("{\"version\":1,\"kind\":\"station\",\"parts\":[{\"id\":\"p1\",\"type\":\"ball\"},{\"id\":\"p1\",\"type\":\"ball\"}]}")]
        public void ADamagedFileIsRefusedWithAReason(string text)
        {
            Design design;
            string problem;
            Assert.That(DesignFile.TryRead(text, out design, out problem), Is.False);
            Assert.That(design, Is.Null);
            Assert.That(problem, Is.Not.Empty);
        }

        [TestCase("station", DesignKind.Station)]
        [TestCase("ship", DesignKind.Ship)]
        public void TheSampleDesignsAreSound(string name, DesignKind kind)
        {
            string text = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Designs", name + FactionFolder.DesignExtension)), problem;
            Design design;
            Assert.That(DesignFile.TryRead(text, out design, out problem), Is.True, problem);
            Assert.That(design.Kind, Is.EqualTo(kind));
            Assert.That(DesignSteps.Overlaps(design), Is.Empty);
            AssertSymmetricInX(design);
            Assert.That(DesignSteps.Build(design, 0).Sum(p => p.Faces.Sum(f => f.Corners.Length - 2)), Is.LessThan(100000));
        }
    }
}
