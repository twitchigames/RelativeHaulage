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
        private static IEnumerable<PartType> Jointed { get { return PartsLibrary.All.Where(t => !t.IsDetail); } }
        private static IEnumerable<string> JointedIds { get { return Jointed.Select(t => t.Id); } }
        private static IEnumerable<string> DetailIds { get { return PartsLibrary.All.Where(t => t.IsDetail).Select(t => t.Id); } }

        private static IEnumerable<TestCaseData> PartsAtLevels
        {
            get { return from id in PartIds from level in Enumerable.Range(0, PartsLibrary.Levels) select new TestCaseData(id, level); }
        }

        private static Dictionary<string, double> Options(params (string key, double value)[] given) { return given.ToDictionary(o => o.key, o => o.value); }

        /// <summary>The starting sizes, the smallest and the largest, and every tiling. A shape has to be sound at all of them.</summary>
        private static IEnumerable<Dictionary<string, double>> SizesOf(PartType type, int level = 0)
        {
            yield return type.Complete(null);
            yield return type.Options.ToDictionary(o => o.Key, o => o.Choices != null ? o.Start : o.Min);
            yield return type.Options.ToDictionary(o => o.Key, o => o.Choices != null ? o.Start : o.Max);
            PartOption tiling = TilingOf(type);
            if (tiling == null || level > 0) yield break;   // plates show at level 0 only
            foreach (PartChoice choice in tiling.Choices) yield return type.Complete(Options(("tiling", choice.Number), ("plates", type.Options.Single(o => o.Key == "plates").Max)));
        }

        private static PartOption TilingOf(PartType type) { return type.Options.SingleOrDefault(o => o.Key == "tiling"); }

        private static double SizeOf(PartShape shape) { return shape.Faces.SelectMany(f => f.Corners).Max(c => c.Length); }

        private static PartShape ShapeOf(DesignPart part) { return PartsLibrary.Find(part.Type).Shape(part.Options, 0); }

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
            foreach (Dictionary<string, double> options in SizesOf(type, level))
            {
                PartShape shape = type.Shape(options, level);
                double size = SizeOf(shape);
                foreach (PartFace f in shape.Faces)
                {
                    // There are millions of faces, so a constraint is only written down for one that is wrong.
                    Vec3 normal = f.Normal, centre = f.Centre;
                    Action<bool, string> check = (isFine, what) => { if (!isFine) Assert.Fail(what + ": " + id + " " + string.Join(" ", options) + " " + f.Material + " at " + centre); };
                    check(PartsMaterials.Find(f.Material) != null, "unknown material");
                    check(Geometry.AreaVector(f.Corners).Length > size * size * 1e-9, "empty");
                    for (int i = 0; i < f.Corners.Length; i++)
                    {
                        Vec3 a = f.Corners[i], b = f.Corners[(i + 1) % f.Corners.Length], c = f.Corners[(i + 2) % f.Corners.Length];
                        check(Math.Abs((a - centre).Dot(normal)) < size * 1e-6, "bent");
                        check(Geometry.Cross((b - a).Normalized(), (c - b).Normalized()).Dot(normal) > 1e-4, "not convex");
                    }
                }
            }
        }

        [TestCaseSource(nameof(PartsAtLevels))]
        public void SidesBelongToAPlateAndShareAnEdgeWithIt(string id, int level)
        {
            PartType type = PartsLibrary.Find(id);
            foreach (PartShape shape in SizesOf(type, level).Select(options => type.Shape(options, level)))
            foreach (PartFace side in shape.Faces)
            {
                if (side.Owner >= 0 != (side.Role == PartFaceRole.Side)) Assert.Fail("only sides have an owner");
                if (side.Role != PartFaceRole.Side) continue;
                PartFace plate = shape.Faces[side.Owner];
                if (plate.Role != PartFaceRole.Surface || side.Corners.Count(c => Array.Exists(plate.Corners, p => p.X == c.X && p.Y == c.Y && p.Z == c.Z)) != 2) Assert.Fail("the corners must be exactly the same");
            }
        }

        [TestCaseSource(nameof(PartsAtLevels))]
        public void NoTwoFacesLieInTheSamePlace(string id, int level)
        {
            PartType type = PartsLibrary.Find(id);
            foreach (Dictionary<string, double> options in SizesOf(type, level).Where(o => o[type.Options[0].Key] == type.Options[0].Start)) AssertNoTwins(id + " " + string.Join(" ", options), type.Shape(options, level));
        }

        private static void AssertNoTwins(string id, PartShape shape)
        {
            double size = SizeOf(shape);
            var seen = new Dictionary<(long, long, long), List<PartFace>>();
            foreach (PartFace f in shape.Faces)
            {
                Vec3 c = f.Centre / (size * 1e-4);
                var key = ((long)Math.Round(c.X), (long)Math.Round(c.Y), (long)Math.Round(c.Z));
                List<PartFace> here;
                if (!seen.TryGetValue(key, out here)) seen[key] = here = new List<PartFace>();
                if (here.Any(o => Math.Abs(o.Normal.Dot(f.Normal)) > 0.999)) Assert.Fail(id + " " + f.Material + " at " + f.Centre);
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
            foreach (Dictionary<string, double> options in SizesOf(type, level))
            {
                PartShape shape = type.Shape(options, level);
                double size = SizeOf(shape), depth = 1e-6 * size;
                var random = new System.Random(7);
                (PartFace Face, Vec3 Centre, double Reach)[] faces = shape.Faces.Select(f => (f, f.Centre, f.Corners.Max(c => (c - f.Centre).SqrLength) * 1.0001)).ToArray();
                Func<Vec3> anyWay = () =>
                {
                    Vec3 v;
                    do v = new Vec3(random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1); while (v.SqrLength > 1 || v.SqrLength < 0.01);
                    return v;
                };
                int rays = options.ContainsKey("tiling") && options["tiling"] != TilingOf(type).Start ? 30 : 150;   // the other tilings lie on the same body
                for (int i = 0; i < rays; i++)
                {
                    Vec3 target = shape.Faces[random.Next(shape.Faces.Count)].Centre + anyWay() * (size * 0.03), eye = anyWay().Normalized() * (size * 3);
                    if (type.IsDetail) eye = new Vec3(eye.X, eye.Y, Math.Abs(eye.Z));   // nobody sees it from inside the surface that it stands on
                    Vec3 way = (target - eye).Normalized();
                    double front = type.IsDetail && way.Z < 0 ? -eye.Z / way.Z : double.PositiveInfinity, back = double.PositiveInfinity;
                    PartFace wrong = null;
                    foreach ((PartFace f, Vec3 centre, double reach) in faces)
                    {
                        double at, facing;
                        if (Geometry.Cross(centre - eye, way).SqrLength > reach) continue;   // the ray passes the face at a distance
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
            foreach (Dictionary<string, double> options in SizesOf(type).Take(3))   // with other tilings they are the same, see ATilingChangesThePlatesButNotTheSurface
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
            foreach (PartType type in Jointed)
                for (int level = 0; level < total.Length; level++) total[level] += type.Shape(NoOptions, level).TriangleCount;
            // Twelve parts of the average kind have to stay under the limits of one station.
            double stations = Jointed.Count() / 12.0;
            Assert.That(total[0], Is.LessThan(100000 * stations));
            Assert.That(total[1], Is.LessThan(25000 * stations));
            Assert.That(total[2], Is.LessThan(5500 * stations));
        }

        // ---- Building a design ----

        [Test]
        public void EveryPartSnapsFaceToFaceOnEverySocket([ValueSource(nameof(JointedIds))] string child)
        {
            const int Share = 8;   // every parent and every child has its turn, but not every pair
            int turn = JointedIds.ToList().IndexOf(child) % Share;
            foreach (PartType parent in Jointed.Where((_, i) => i % Share == turn))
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

        // ---- Moving and turning freely ----

        private static readonly Vec3 Right = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0), Front = new Vec3(0, 0, 1);

        private static void AssertSamePlace(DesignPlacement a, DesignPlacement b, double tolerance = 1e-6)
        {
            AssertSame(a.At, b.At, tolerance);
            AssertSame(a.X, b.X, 1e-9);
            AssertSame(a.Y, b.Y, 1e-9);
            AssertSame(a.Z, b.Z, 1e-9);
        }

        /// <summary>A beam on a ball, with a ball and a deck further out and a mast on the beam.</summary>
        private static Design Arm()
        {
            Design design = Attach(Attach(Attach(One("ball"), "pole", "p1", "right"), "ball", "p2", "end", ("size", 120)), "deck", "p3", "front");
            return Stick(design, "mast", new Vec3(DesignSteps.Placements(design)["p2"].At.X + 50, 500, 1), Down);
        }

        [Test]
        public void ATurnGoesThereAndBack()
        {
            foreach (double angle in new[] { 0.1, 1.5, 3.1, Math.PI, -2.0, 6.0 })
                foreach (Vec3 axis in new[] { Right, Up, Front, new Vec3(1, -2, 0.5), -Up })
                {
                    DesignTurn turn = DesignTurn.About(axis, angle), read = DesignTurn.Of(turn.Placement);
                    AssertSame(read.Direction(new Vec3(1, 2, 3)), turn.Direction(new Vec3(1, 2, 3)), 1e-9);
                    Assert.That(turn.Then(DesignTurn.About(axis, -angle)).IsNone);
                }
            AssertSame(DesignTurn.About(Up, Math.PI / 2).Direction(Front), Right, 1e-12, "anticlockwise");
            AssertSame(DesignTurn.About(Up, Math.PI / 2).Then(DesignTurn.About(Front, Math.PI / 2)).Direction(Front), Up, 1e-12, "first one, then the other");
            Assert.Throws<ArgumentException>(() => new DesignTurn(0, 0, 0, 0));
        }

        [Test]
        public void NoAdjustmentChangesNothing()
        {
            Design design = Arm();
            string text = DesignFile.Write(design);
            Assert.That(text, Does.Not.Contain("moved").And.Not.Contain("turned"));
            Assert.That(DesignFile.Write(DesignSteps.Adjust(design, "p2", Vec3.Zero, DesignTurn.None)), Is.EqualTo(text));
            Design changed = DesignSteps.TurnBy(DesignSteps.MoveBy(design, "p2", new Vec3(5, 6, 7), AdjustAxes.Design), "p2", Up, 1, AdjustAxes.Part);
            Assert.That(DesignFile.Write(changed), Does.Contain("moved").And.Contain("turned"));
            Assert.That(DesignFile.Write(DesignSteps.ClearAdjustment(changed, "p2")), Is.EqualTo(text));
        }

        [TestCase("pole")]
        [TestCase("deck")]
        [TestCase("spire")]
        public void TurningKeepsTheCentreInItsPlace(string type)
        {
            Design design = DesignSteps.MoveBy(Attach(One("ball"), type, "p1", "right"), "p2", new Vec3(3, 40, -8), AdjustAxes.Design);
            Vec3 centre = DesignSteps.CentreOf(design, "p2");
            foreach (AdjustAxes axes in new[] { AdjustAxes.Part, AdjustAxes.Design })
                foreach (Vec3 axis in new[] { Right, Up, Front })
                {
                    design = DesignSteps.TurnBy(design, "p2", axis, 0.7, axes);
                    AssertSame(DesignSteps.CentreOf(design, "p2"), centre, 1e-9);
                }
        }

        [Test]
        public void MovesAndTurnsFollowTheAxesThatWereAskedFor()
        {
            Design design = Arm();
            DesignPlacement before = DesignSteps.Placements(design)["p3"];
            AssertSame(DesignSteps.Placements(DesignSteps.MoveBy(design, "p3", new Vec3(0, 9, 0), AdjustAxes.Design))["p3"].At, before.At + new Vec3(0, 9, 0), 1e-9);
            Design tilted = DesignSteps.TurnBy(design, "p3", Front, Math.PI / 2, AdjustAxes.Design);
            DesignPlacement after = DesignSteps.Placements(tilted)["p3"];
            AssertSame(after.Y, DesignTurn.About(Front, Math.PI / 2).Direction(before.Y), 1e-9);
            AssertSame(DesignSteps.Placements(DesignSteps.MoveBy(tilted, "p3", new Vec3(0, 9, 0), AdjustAxes.Part))["p3"].At, after.At + after.Y * 9, 1e-9);
            AssertSame(DesignSteps.Placements(DesignSteps.TurnBy(tilted, "p3", Up, 0.5, AdjustAxes.Part))["p3"].Y, after.Y, 1e-9, "round its own top");
        }

        [Test]
        public void EverythingThatHangsOnAPartGoesAlong()
        {
            Design design = Arm(), moved = DesignSteps.TurnBy(DesignSteps.MoveBy(design, "p2", new Vec3(10, 60, -30), AdjustAxes.Design), "p2", new Vec3(1, 1, 0), 0.8, AdjustAxes.Design);
            Dictionary<string, DesignPlacement> before = DesignSteps.Placements(design), after = DesignSteps.Placements(moved);
            foreach (string id in new[] { "p3", "p4", "p5" }) AssertSamePlace(after["p2"].Inverse().Of(after[id]), before["p2"].Inverse().Of(before[id]));
            AssertSamePlace(after["p1"], before["p1"]);
            Assert.That(DesignSteps.Branch(moved, "p2").Count, Is.EqualTo(4));
        }

        [Test]
        public void AnAdjustedPartKeepsItsSocketAndShowsTheFacesAtTheJoint()
        {
            Design design = Attach(One("ball"), "pole", "p1", "right"), moved = DesignSteps.MoveBy(design, "p2", new Vec3(30, 0, 0), AdjustAxes.Design);
            Assert.That(DesignSteps.OpenSockets(moved).Count, Is.EqualTo(DesignSteps.OpenSockets(design).Count));
            Func<Design, int> faces = d => DesignSteps.Build(d, 0).Sum(p => p.Faces.Count);
            Assert.That(faces(design), Is.LessThan(faces(moved)));
            Assert.That(faces(moved), Is.EqualTo(moved.Parts.Sum(p => ShapeOf(p).Faces.Count)));
        }

        [Test]
        public void AMirroredBranchIsAdjustedTheOtherWay()
        {
            Design design = DesignSteps.TurnBy(DesignSteps.MoveBy(Arm(), "p2", new Vec3(12, 30, 5), AdjustAxes.Design), "p2", new Vec3(0.2, 0.4, 1), 0.6, AdjustAxes.Design);
            design = DesignSteps.TurnBy(DesignSteps.MoveBy(design, "p4", new Vec3(0, 15, 5), AdjustAxes.Part), "p4", Right, 0.4, AdjustAxes.Part);
            design = DesignSteps.TurnBy(design, "p5", new Vec3(1, 0, 0.3), 0.3, AdjustAxes.Design);
            Design both = DesignSnap.Mirror(design, "p2");
            Assert.That(both.Parts.Count, Is.EqualTo(9));
            AssertSymmetricInX(both);
            Vec3 one = DesignSteps.CentreOf(both, "p2"), other = DesignSteps.CentreOf(both, "p6");
            AssertSame(other, new Vec3(-one.X, one.Y, one.Z), 1e-6);
        }

        [Test]
        public void ResizingAndRemovingKeepTheAdjustment()
        {
            Design design = DesignSteps.TurnBy(DesignSteps.MoveBy(Arm(), "p3", new Vec3(0, 20, 0), AdjustAxes.Design), "p3", Up, 0.5, AdjustAxes.Design);
            DesignShift shift = design.Part("p3").At.Shift;
            Assert.That(DesignSteps.Change(design, "p3", Options(("size", 150))).Part("p3").At.Shift, Is.SameAs(shift));
            Assert.That(DesignSteps.Remove(design, "p4").Part("p3").At.Shift, Is.SameAs(shift));
            Design onSurface = DesignSteps.MoveBy(design, "p5", new Vec3(0, 2, 0), AdjustAxes.Design);
            Assert.That(DesignSteps.Change(onSurface, "p2", Options(("length", 400))).Part("p5").At.Shift, Is.SameAs(onSurface.Part("p5").At.Shift));
            Assert.That(DesignSteps.Turn(design, "p3", 1).Part("p3").At.Shift, Is.SameAs(shift));
        }

        [Test]
        public void FillingUsesTheSameAdjustment()
        {
            Design ball = One("ball");
            Snap plain = DesignSnap.Find(ball, "pole", NoOptions, SnapAim.Near(PlaceOf(ball, "p1", "right")));
            var first = new Snap(plain.Joint.WithShift(new DesignShift(new Vec3(0, 0, 0), DesignTurn.About(Up, 0.2))), plain.Options, plain.Placement, false, 0);
            List<Snap> rest = DesignSnap.Alike(ball, "pole", first);
            Assert.That(rest, Is.Not.Empty);
            foreach (Snap s in rest)
            {
                Assert.That(s.Joint.Shift, Is.SameAs(first.Joint.Shift));
                AssertSamePlace(DesignSteps.Placements(DesignSteps.Add(ball, "pole", s.Options, s.Joint))["p2"], s.Placement);
            }
        }

        [Test]
        public void APartCannotGetLost()
        {
            Design design = Attach(One("ball"), "ball", "p1", "right");
            double limit = DesignSteps.MoveLimit(design, "p2");
            Vec3 start = DesignSteps.CentreOf(design, "p2");
            Design far = DesignSteps.MoveBy(design, "p2", new Vec3(0, 1e7, 0), AdjustAxes.Design);
            AssertSame(DesignSteps.CentreOf(far, "p2"), start + new Vec3(0, limit, 0), 1e-6);
            Design small = DesignSteps.Change(far, "p2", Options(("size", 10)));
            Assert.That(small.Part("p2").At.Shift.Move.Length, Is.EqualTo(DesignSteps.MoveLimit(small, "p2")).Within(1e-6));
            string problem, text = DesignFile.Write(far).Replace(limit.ToString("R", System.Globalization.CultureInfo.InvariantCulture), "90000");
            Design read;
            Assert.That(DesignFile.TryRead(text, out read, out problem), Is.EqualTo(text == DesignFile.Write(far)));
        }

        [Test]
        public void TheFirstPartCannotBeAdjusted()
        {
            Design ball = One("ball");
            Assert.Throws<ArgumentException>(() => DesignSteps.Adjust(ball, "p1", Right, DesignTurn.None));
            Assert.Throws<ArgumentException>(() => DesignSteps.MoveBy(ball, "p1", Right, AdjustAxes.Design));
            Assert.Throws<ArgumentException>(() => DesignSteps.TurnBy(ball, "p1", Right, 1, AdjustAxes.Part));
            Assert.Throws<ArgumentException>(() => DesignSteps.ClearAdjustment(ball, "p1"));
        }

        [Test]
        public void AnAdjustmentSurvivesTheFile()
        {
            Design design = DesignSteps.TurnBy(DesignSteps.MoveBy(Arm(), "p5", new Vec3(0.1, 2.7, 1 / 3.0), AdjustAxes.Design), "p5", new Vec3(1, 2, 3), 2.9, AdjustAxes.Design), read;
            design = DesignSteps.TurnBy(design, "p2", new Vec3(1, 2, 3), -1.1, AdjustAxes.Part);
            string text = DesignFile.Write(design), problem;
            Assert.That(DesignFile.TryRead(text, out read, out problem), Is.True, problem);
            Assert.That(DesignFile.Write(read), Is.EqualTo(text));
            foreach (DesignPart p in design.Parts) AssertSamePlace(DesignSteps.Placements(read)[p.Id], DesignSteps.Placements(design)[p.Id], 1e-9);
        }

        [TestCase("\"moved\":[0,90000,0]")]
        [TestCase("\"moved\":[0,0]")]
        [TestCase("\"moved\":null")]
        [TestCase("\"turned\":[0,0,0,0]")]
        [TestCase("\"turned\":[1,0,0]")]
        [TestCase("\"turned\":[1e300,1e300,0,0]")]
        public void ADamagedAdjustmentIsRefused(string shift)
        {
            Design design;
            string problem, text = "{\"version\":1,\"kind\":\"ship\",\"parts\":[{\"id\":\"p1\",\"type\":\"ball\"},{\"id\":\"p2\",\"type\":\"ball\",\"at\":{\"part\":\"p1\",\"socket\":\"right\",\"own\":\"left\"," + shift + "}}]}";
            Assert.That(DesignFile.TryRead(text, out design, out problem), Is.False);
            Assert.That(problem, Does.Contain("p2"));
        }

        [TestCase("ring", 'Y')]
        [TestCase("drum", 'Z')]
        public void ATiltedPartSpinsRoundItsTiltedAxis(string type, char axis)
        {
            Design design = Attach(One("ball"), type, "p1", "top");
            Design tilted = DesignSteps.TurnBy(design, "p2", Right, 0.5, AdjustAxes.Design);
            DesignSpin before = DesignSpin.Of(DesignSteps.Build(design, 0)[1]), after = DesignSpin.Of(DesignSteps.Build(tilted, 0)[1]);
            AssertSame(after.Axis, DesignTurn.About(Right, 0.5).Direction(before.Axis), 1e-9);
            AssertSame(after.Centre, before.Centre, 1e-6, "it turned round its middle, and the axis runs through there");
            Assert.That(after.RadiansPerSecond, Is.EqualTo(before.RadiansPerSecond).Within(1e-12));
            DesignPlacement place = DesignSteps.Placements(tilted)["p2"];
            AssertSame(after.Axis, axis == 'Y' ? place.Y : place.Z, 1e-9);
        }

        // ---- Nothing is made twice ----

        [Test]
        public void PartsThatDidNotChangeKeepTheirShapesAndFaces()
        {
            Design design = Arm();
            List<PlacedPart> before = DesignSteps.Build(design, 0);
            PartType ball = PartsLibrary.Find("ball");
            for (int size = 0; size < 900; size++) ball.Shape(Options(("size", 1000 + size)), 2);   // more than are remembered
            GC.Collect();
            Design moved = DesignSteps.MoveBy(DesignSteps.Turn(design, "p5", 1), "p5", Up, AdjustAxes.Part);
            List<PlacedPart> after = DesignSteps.Build(Attach(moved, "collar", "p1", "left"), 0);
            for (int i = 0; i < before.Count; i++)
            {
                Assert.That(after[i].Shape, Is.SameAs(before[i].Shape), before[i].Part.Id);
                if (i > 0) Assert.That(after[i].Faces, Is.SameAs(before[i].Faces), before[i].Part.Id);
            }
            Assert.That(ball.Shape(before[0].Part.Options, 0), Is.SameAs(before[0].Shape), "also when asked for by its options");
        }

        [Test]
        public void StepsKeepTheDecals()
        {
            Decal decal = new Decal(1, "p1", DecalSource.Picture, "test.png", new DesignSpot(new Vec3(0, 100, 0), Up, Front), 10, 1, 0, 0xffffff);
            Design design = Arm().WithDecals(new[] { decal });
            Assert.That(DesignSteps.Add(design, "collar", NoOptions, new DesignJoint("p1", "left", "start")).Decals, Is.EqualTo(new[] { decal }));
            Assert.That(DesignSteps.MoveBy(design, "p2", Up, AdjustAxes.Design).Decals, Is.EqualTo(new[] { decal }));
        }

        // ---- Tilings ----

        private static IEnumerable<TestCaseData> PartsWithTilings { get { return from t in PartsLibrary.All where TilingOf(t) != null from c in TilingOf(t).Choices select new TestCaseData(t.Id, c.Number); } }

        [TestCaseSource(nameof(PartsWithTilings))]
        public void ATilingChangesThePlatesButNotTheSurface(string id, int tiling)
        {
            PartType type = PartsLibrary.Find(id);
            PartShape usual = type.Shape(NoOptions, 0), other = type.Shape(Options(("tiling", tiling)), 0);
            double size = SizeOf(usual);
            Assert.That(SizeOf(other), Is.EqualTo(size).Within(size * 0.03));
            AssertSame(other.Centre, usual.Centre, size * 0.01);
            foreach (PartSocket s in usual.Sockets) AssertSame(other.Socket(s.Name).At, s.At, 1e-9);
            PartFace[] plates = other.Faces.Where(f => f.Role == PartFaceRole.Surface).ToArray();
            foreach (PartFace f in plates.Where((_, i) => i % (plates.Length / 100 + 1) == 0))   // about a hundred of them
            {
                double off = usual.Faces.Where(u => u.Role != PartFaceRole.Side && Math.Abs((u.Corners[0] - f.Centre).Dot(u.Normal)) < size * 0.05 && u.Normal.Dot(f.Normal) > 0.8).Select(u => DistanceTo(u, f.Centre)).DefaultIfEmpty(double.MaxValue).Min();
                Assert.That(off, Is.LessThan(size * 0.05), f.Material + " at " + f.Centre);
            }
        }

        private static double DistanceTo(PartFace face, Vec3 p)
        {
            Vec3 flat = p - face.Normal * (p - face.Centre).Dot(face.Normal);
            double least = double.MaxValue;
            bool inside = true;
            for (int i = 0; i < face.Corners.Length; i++)
            {
                Vec3 a = face.Corners[i], b = face.Corners[(i + 1) % face.Corners.Length];
                inside &= Geometry.Cross(b - a, flat - a).Dot(face.Normal) >= 0;
                least = Math.Min(least, (Geometry.ClosestOnLine(p, a, b) - p).Length);
            }
            return inside ? (p - flat).Length : least;
        }

        [TestCaseSource(nameof(PartsWithTilings))]
        public void ATilingIsTheSameOnTheLeftAndTheRight(string id, int tiling)
        {
            PartType type = PartsLibrary.Find(id);
            // What hangs on the side, like a wing, is the same above and below instead, or in front and behind.
            PartShape shape = type.Shape(Options(("tiling", tiling)), 0);
            Assert.That(type.Options.Any(o => o.Key == "span") ? DesignSnap.IsSymmetric(shape, Up) || DesignSnap.IsSymmetric(shape, Front) : DesignSnap.IsSymmetric(shape, Right));
        }

        [TestCaseSource(nameof(PartsWithTilings))]
        public void PlatesOfATilingHaveCornersThatThePaintKnows(string id, int tiling)
        {
            PartShape shape = PartsLibrary.Find(id).Shape(Options(("tiling", tiling)), 0);
            foreach (PartFace f in shape.Faces.Where(f => f.Role == PartFaceRole.Side).Select(f => shape.Faces[f.Owner]).Distinct())
                if (f.Corners.Length < 3 || (f.Corners.Length > 8 && f.Corners.Length < 12)) Assert.Fail("only a plate on a pole may have so many corners: " + f.Corners.Length);
        }

        [Test]
        public void AFinerSkinHasMorePlatesAndOldFilesKeepTheirLook()
        {
            foreach (PartType type in PartsLibrary.All.Where(t => TilingOf(t) != null))
            {
                PartOption plates = type.Options.Single(o => o.Key == "plates");
                Func<double, int> faces = p => type.Shape(Options(("plates", p)), 0).Faces.Count;
                Assert.That(faces(plates.Min), Is.LessThanOrEqualTo(faces(plates.Start)), type.Id);
                Assert.That(faces(plates.Start), Is.LessThan(faces(plates.Max)), type.Id);
                Assert.That(type.Complete(Options(("tiling", 99)))["tiling"], Is.EqualTo(TilingOf(type).Start), "a tiling from a newer game");
            }
            Assert.That((int)PartTiling.Hexagons * 100000000 + (int)PartTiling.Squares * 10000000 + (int)PartTiling.Bricks * 1000000 + (int)PartTiling.Planks * 100000 + (int)PartTiling.Bands * 10000
                        + (int)PartTiling.Triangles * 1000 + (int)PartTiling.Diamonds * 100 + (int)PartTiling.Scales * 10 + (int)PartTiling.Smooth, Is.EqualTo(123456789), "these are in saved files");
        }

        // ---- Sizes ----

        [Test]
        public void NoPartGetsTooManyFacesAtAnySize([ValueSource(nameof(PartIds))] string id)
        {
            PartType type = PartsLibrary.Find(id);
            var designs = new List<Dictionary<string, double>> { new Dictionary<string, double>() };
            PartTiling[] light = { PartTiling.Planks, PartTiling.Bands, PartTiling.Smooth };   // these never have the most triangles
            foreach (PartOption o in type.Options)   // every mix of small, middle and large with the finest plates
                designs = designs.SelectMany(d => (o.Choices != null ? o.Choices.Select(c => (double)c.Number).Where(c => !light.Contains((PartTiling)(int)c)) : o.Key == "joint" ? new[] { o.Min } : o.Key == "plates" ? new[] { o.Max } : new[] { o.Min, Math.Sqrt(o.Start * o.Max), o.Max }).Select(v => new Dictionary<string, double>(d) { { o.Key, o.Nearest(v) } })).ToList();
            foreach (Dictionary<string, double> options in designs)
                Assert.That(type.Shape(options, 0).TriangleCount, Is.LessThan(17000), string.Join(" ", options));
        }

        [TestCase("ring")]
        [TestCase("ball")]
        [TestCase("frame")]
        public void ALargerPartHasMorePieces(string id)
        {
            PartType type = PartsLibrary.Find(id);
            int small = type.Shape(Options(("size", 50)), 0).Faces.Count, usual = type.Shape(Options(("size", 400)), 0).Faces.Count, huge = type.Shape(Options(("size", 4000)), 0).Faces.Count;
            Assert.That(small, Is.LessThan(usual));
            Assert.That(usual, Is.LessThan(huge));
        }

        [TestCaseSource(nameof(JointedIds))]
        public void PartsStayConnectedWhenTheyGrow(string id)
        {
            PartType type = PartsLibrary.Find(id);
            Design design = One(id);
            foreach (OpenSocket socket in DesignSteps.OpenSockets(design)) design = Attach(design, "collar", "p1", socket.Socket.Name);
            foreach (double size in new[] { type.Options[0].Min, type.Options[0].Max })
            {
                Design grown = DesignSteps.Change(design, "p1", type.Complete(new Dictionary<string, double> { { type.Options[0].Key, size } }));
                Dictionary<string, DesignPlacement> places = DesignSteps.Placements(grown);
                foreach (DesignPart p in grown.Parts.Skip(1))
                {
                    PartSocket on = ShapeOf(grown.Part("p1")).Socket(p.At.Socket), own = ShapeOf(p).Socket(p.At.Own);
                    AssertSame(places["p1"].Point(on.At), places[p.Id].Point(own.At), size * 1e-9);
                }
            }
        }

        [Test]
        public void AJointThatIsInUseDoesNotGrow()
        {
            Design ball = One("ball"), joined = Attach(ball, "pole", "p1", "right");
            Func<Design, double> size = d => ShapeOf(DesignSteps.Change(d, "p1", Options(("size", 2000))).Part("p1")).Socket("right").Size;
            Assert.That(size(joined), Is.EqualTo(ShapeOf(ball.Part("p1")).Socket("right").Size));
            Assert.That(size(ball), Is.GreaterThan(size(joined)));
        }

        [Test]
        public void AJointGrowsWithThePartOnlyIfNobodyChoseIt()
        {
            PartType ring = PartsLibrary.Find("ring");
            Assert.That(ring.Complete(Options(("size", 5000)))["joint"], Is.GreaterThan(ring.Complete(null)["joint"]));
            Assert.That(ring.Complete(Options(("size", 5000), ("joint", 50)))["joint"], Is.EqualTo(50));
        }

        // ---- Standing on a surface ----

        /// <summary>Looks along a ray at a design and puts a detail where it hits.</summary>
        private static Snap Look(Design design, string type, Vec3 from, Vec3 way, out SurfaceFace face, out Surface surface, params (string, double)[] options)
        {
            surface = DesignSurface.Of(DesignSteps.Build(design, 0));
            double distance;
            face = surface.Hit(from, way, out distance);
            return DesignDetail.Find(design, type, Options(options), face, from + way * distance);
        }

        private static Design Stick(Design design, string type, Vec3 from, Vec3 way, params (string, double)[] options)
        {
            SurfaceFace face;
            Surface surface;
            Snap snap = Look(design, type, from, way, out face, out surface, options);
            return DesignSteps.Add(design, type, snap.Options, snap.Joint);
        }

        private static readonly Vec3 Down = new Vec3(0, -1, 0);

        [Test]
        public void ADetailStandsWhereTheRayHits([ValueSource(nameof(DetailIds))] string id)
        {
            SurfaceFace face;
            Surface surface;
            Design hull = One("pole");
            Snap snap = Look(hull, id, new Vec3(1, 500, 60), Down, out face, out surface);
            AssertSame(snap.Placement.Z, new Vec3(0, 1, 0), 1e-9, "it looks away from the surface");
            Assert.That(Math.Abs(snap.Placement.Y.Z), Is.EqualTo(1.0).Within(1e-9), "it follows the edges");
            Assert.That(new Vec3(snap.Placement.At.X - 1, 0, snap.Placement.At.Z - 60).Length, Is.LessThan(1e-9));
            Design added = DesignSteps.Add(hull, id, snap.Options, snap.Joint);
            AssertSame(DesignSteps.Placements(added)["p2"].At, snap.Placement.At, 1e-9);
            Assert.That(DesignSteps.Overlaps(added), Is.Empty, "it may touch what it stands on");
            Assert.That(DesignSteps.OpenSockets(added).Count, Is.EqualTo(DesignSteps.OpenSockets(hull).Count));
            Assert.That(DesignSteps.Build(added, 0)[0].Faces.Count, Is.EqualTo(DesignSteps.Build(hull, 0)[0].Faces.Count), "it covers no face");
        }

        [Test]
        public void ADetailWithoutASizeFitsItsFaceAndOneWithASizeKeepsIt()
        {
            SurfaceFace face;
            Surface surface;
            Design pole = One("pole", ("length", 100), ("joint", 10));
            Snap fitted = Look(pole, "hatch", new Vec3(0, 500, 25), Down, out face, out surface);
            Assert.That(fitted.Options["size"], Is.LessThan(2.0 * face.Radius));
            Assert.That(Look(pole, "hatch", new Vec3(0, 500, 25), Down, out face, out surface, ("size", 40)).Options["size"], Is.EqualTo(40));
        }

        [Test]
        public void TheMiddleOfAFaceAndFineTurnsCanBeAskedFor()
        {
            SurfaceFace face;
            Surface surface;
            Design pole = One("pole");
            Vec3 from = new Vec3(1, 500, 60);
            Snap plain = Look(pole, "hatch", from, Down, out face, out surface);
            Vec3 middle = DesignDetail.Find(pole, "hatch", NoOptions, face, plain.Placement.At, true).Joint.Spot.At;
            AssertSame(new Vec3(middle.X, 0, middle.Z), new Vec3(face.Centre.X, 0, face.Centre.Z), 1e-9);
            Snap turned = DesignDetail.Find(pole, "hatch", NoOptions, face, plain.Placement.At, false, 3);
            Assert.That(turned.Placement.Y.Dot(plain.Placement.Y), Is.EqualTo(Math.Cos(Math.PI / 4)).Within(1e-9));
            Design added = DesignSteps.Add(pole, "hatch", plain.Options, plain.Joint);
            AssertSame(DesignSteps.Placements(DesignSteps.Turn(added, "p2", 3))["p2"].Y, turned.Placement.Y, 1e-9);
            AssertSame(DesignSteps.Placements(DesignSteps.Turn(added, "p2", -24))["p2"].Y, plain.Placement.Y, 1e-9);
        }

        [Test]
        public void FillingPutsOneOnEveryAlikeFaceWithoutTouching()
        {
            SurfaceFace face;
            Surface surface;
            Design pole = One("pole");
            Snap first = Look(pole, "radiator", new Vec3(0, 500, 60), Down, out face, out surface);
            List<Snap> rest = DesignDetail.Fill(pole, "radiator", first, face, surface.Whole(face));
            Assert.That(rest.Count, Is.GreaterThanOrEqualTo(2));
            Design filled = DesignSteps.Add(pole, "radiator", first.Options, first.Joint);
            foreach (Snap s in rest) filled = DesignSteps.Add(filled, "radiator", s.Options, s.Joint);
            Assert.That(DesignSteps.Overlaps(filled), Is.Empty);
        }

        [Test]
        public void ADetailCanBeMirroredOnItsOwnPartAndOnlyOnce()
        {
            Design ball = Stick(One("ball"), "dome", new Vec3(40, 500, 30), Down);
            Design two = DesignSnap.Mirror(ball, "p2");
            Assert.That(two.Parts.Count, Is.EqualTo(3));
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(two);
            AssertSame(places["p3"].At, new Vec3(-places["p2"].At.X, places["p2"].At.Y, places["p2"].At.Z), 0.01);
            AssertSymmetricInX(two);
            Assert.That(two.Part("p3").At.Part, Is.EqualTo("p1"));
            Design all = two;
            for (int i = 0; i < 6; i++) all = DesignSnap.Mirror(all, "p2");
            Assert.That(all.Parts.Count, Is.EqualTo(5), "one more across each other plane, and then no more");
        }

        [Test]
        public void MirroringABranchTakesItsDetailsAlong()
        {
            Design design = Attach(One("ball"), "pole", "p1", "right");
            design = Stick(design, "mast", new Vec3(DesignSteps.Placements(design)["p2"].At.X + 50, 500, 1), Down);
            Assert.That(design.Part("p3").At.Part, Is.EqualTo("p2"));
            Design both = DesignSnap.Mirror(design, "p2");
            Assert.That(both.Parts.Count, Is.EqualTo(5));
            AssertSymmetricInX(both);
            Assert.That(DesignSteps.Remove(both, "p2").Parts.Select(p => p.Id), Is.EqualTo(new[] { "p1", "p4", "p5" }));
        }

        [TestCase(150)]
        [TestCase(520)]
        [TestCase(3500)]
        public void ADetailStaysOnTheSurfaceWhenItsPartIsResized(double size)
        {
            foreach (string type in new[] { "ball", "ring" })
            {
                Design design = Stick(One(type), "dome", new Vec3(type == "ball" ? 40 : 165, 500, 2), Down, ("size", 5));
                Design resized = DesignSteps.Change(design, "p1", Options(("size", size)));
                DesignSpot spot = resized.Part("p2").At.Spot;
                Assert.That(spot.IsOn(ShapeOf(resized.Part("p1")), 1e-6), type);
                Assert.That(spot.Out.Y, Is.GreaterThan(0.5), type);
            }
        }

        [Test]
        public void OnlyWhatStandsOnATurningPartRidesOnIt()
        {
            Design design = Attach(One("ring"), "spire", "p1", "top");
            design = Stick(design, "mast", new Vec3(165, 500, 2), Down);
            List<PlacedPart> built = DesignSteps.Build(design, 0);
            Assert.That(built[2].Part.At.Part, Is.EqualTo("p1"));
            Assert.That(built.Select(p => p.RidesOn), Is.EqualTo(new[] { null, null, "p1" }));
        }

        [Test]
        public void APartWithJointsCanStandOnASurfaceToo()
        {
            Design design = Stick(One("ball", ("size", 400)), "spire", new Vec3(90, 500, 60), Down, ("height", 50));
            design = Attach(design, "collar", "p1", "top");
            Assert.That(design.Part("p2").At.Own, Is.EqualTo("base"));
            Assert.That(DesignSteps.Placements(design)["p2"].Y.Y, Is.GreaterThan(0.8));
        }

        [Test]
        public void ASpotSurvivesTheFileAndWrongSpotsAreRefused()
        {
            Design design = Stick(One("ball"), "dome", new Vec3(40, 500, 30), Down), read;
            string text = DesignFile.Write(design), problem;
            Assert.That(DesignFile.TryRead(text, out read, out problem), Is.True, problem);
            Assert.That(DesignFile.Write(read), Is.EqualTo(text));
            DesignJoint spot = design.Part("p2").At;
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(design, "dome", NoOptions, new DesignJoint("p1", "top", null)), "a detail has no joint");
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(design, "pole", NoOptions, spot), "a pole needs its own joint");
            Assert.Throws<ArgumentException>(() => DesignSteps.Add(new Design("Test", DesignKind.Ship), "dome", NoOptions, null));
        }

        [TestCase("5")]
        [TestCase("{\"at\":[0,1],\"out\":[0,1,0],\"up\":[0,0,1]}")]
        [TestCase("{\"at\":[0,1,0],\"out\":[0,0,0],\"up\":[0,0,1]}")]
        [TestCase("{\"at\":[0,1e300,0],\"out\":[0,1,0],\"up\":[0,0,1]}")]
        [TestCase("{\"at\":[0,1,0],\"out\":[0,1,0],\"up\":[0,0,1],\"sink\":1e300}")]
        public void ADamagedSpotIsRefused(string spot)
        {
            Design design;
            string problem, text = "{\"version\":1,\"kind\":\"ship\",\"parts\":[{\"id\":\"p1\",\"type\":\"ball\"},{\"id\":\"p2\",\"type\":\"dome\",\"at\":{\"part\":\"p1\",\"spot\":" + spot + "}}]}";
            Assert.That(DesignFile.TryRead(text, out design, out problem), Is.False);
            Assert.That(problem, Does.Contain("p2"));
        }

        [Test]
        public void ARayDoesNotFindASocketBehindAnotherPart()
        {
            Design design = Attach(One("ball", ("size", 100)), "ball", "p1", "front", ("size", 300));
            Vec3 right = PlaceOf(design, "p1", "right"), eye = new Vec3(-right.X * 0.2, 0, 1500);
            Snap snap = DesignSnap.Find(design, "deck", NoOptions, SnapAim.Along(eye, right - eye));
            Assert.That(snap == null || snap.Joint.Part == "p2");
        }

        [Test]
        public void TheOpeningOfARingIsFree()
        {
            PartShape ring = PartsLibrary.Find("ring").Shape(NoOptions, 2), ball = PartsLibrary.Find("ball").Shape(Options(("size", 40)), 2);
            Func<double, double, bool> touches = (x, z) => DesignSteps.Overlap(ring, DesignPlacement.Identity, ball, DesignPlacement.MovedTo(new Vec3(x, 0, z)));
            Assert.That(touches(86, 50), Is.False, "between two spokes");
            Assert.That(touches(100, 0), Is.True, "on a spoke");
            Assert.That(touches(0, 170), Is.True, "in the rim");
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
