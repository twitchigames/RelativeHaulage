using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class DesignerSessionTests
    {
        private static readonly Dictionary<string, double> AsItComes = new Dictionary<string, double>();
        private static readonly Paint Red = new Paint(PaintStyle.Armor, 0xd32a20);

        private static DesignerSession BallAndBeam()
        {
            var session = new DesignerSession(new Design("Test", DesignKind.Station));
            session.Add("ball", AsItComes, null);
            session.Add("pole", AsItComes, new DesignJoint("p1", PartsLibrary.Find("ball").Shape(AsItComes, 0).Sockets[0].Name, PartsLibrary.Find("pole").Shape(AsItComes, 0).Sockets[0].Name));
            return session;
        }

        private static SurfaceFace Plate(DesignerSession s, string part) { return s.Surface.Faces.Where(f => f.Part == part && Surface.IsMain(f)).OrderByDescending(f => f.Corners.Length == 6).ThenByDescending(f => f.Area).First(); }

        [Test]
        public void EveryFaceHasANameOfItsOwn()
        {
            foreach (PartType type in PartsLibrary.All)
            {
                var session = new DesignerSession(new Design("Test", DesignKind.Station));
                if (type.IsDetail)
                {
                    session.Add("ball", AsItComes, null);
                    session.Add(type.Id, AsItComes, new DesignJoint("p1", new DesignSpot(new Vec3(0, 100, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1))));
                }
                else session.Add(type.Id, AsItComes, null);
                string[] twice = session.Surface.Faces.GroupBy(f => f.Key).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
                Assert.IsEmpty(twice, type.Id);
            }
        }

        [Test]
        public void UndoGoesBackThroughPaintAndPartsInOrder()
        {
            DesignerSession s = BallAndBeam();
            SurfaceFace plate = Plate(s, "p1");
            s.Paint(new[] { plate }, (f, p) => Red);
            s.Remove("p2");
            Assert.AreEqual(1, s.Bare.Parts.Count);
            s.Undo();
            Assert.AreEqual(2, s.Bare.Parts.Count);
            Assert.AreEqual(1, s.Book.Count);
            CollectionAssert.AreEquivalent(new[] { "p1" }, s.Undo());
            Assert.AreEqual(0, s.Book.Count);
            s.Redo();
            Assert.AreEqual(1, s.Book.Count);
        }

        [Test]
        public void AStrokeIsOneStep()
        {
            DesignerSession s = BallAndBeam();
            s.BeginStroke();
            foreach (SurfaceFace f in s.Surface.Faces.Where(Surface.IsMain).Take(5).ToArray()) s.Paint(new[] { f }, (x, p) => Red);
            s.EndStroke();
            s.Undo();
            Assert.AreEqual(0, s.Book.Count);
            Assert.AreEqual(2, s.Bare.Parts.Count);
        }

        [Test]
        public void PaintStaysOnAPartThatMoves()
        {
            DesignerSession s = BallAndBeam();
            s.Paint(new[] { Plate(s, "p2") }, (f, p) => Red);
            s.Resize("p1", new Dictionary<string, double> { { "size", 300 } });
            Assert.AreEqual(1, s.Surface.Faces.Count(f => s.Book.Own(f).HasValue));
        }

        [Test]
        public void PaintStaysOnAPartThatIsResized()
        {
            DesignerSession s = BallAndBeam();
            s.Paint(s.Reach(Plate(s, "p1"), PaintScope.Whole, false, false, false), (f, p) => Red);
            int painted = s.Book.Count;
            s.Resize("p1", new Dictionary<string, double> { { "size", 300 } });
            Assert.AreEqual(painted, s.Surface.Faces.Count(f => s.Book.Own(f).HasValue));
            s.Undo();
            Assert.AreEqual(painted, s.Surface.Faces.Count(f => s.Book.Own(f).HasValue));
        }

        [Test]
        public void GrowingWhileAButtonIsHeldIsOneStep()
        {
            DesignerSession s = BallAndBeam();
            s.Paint(s.Reach(Plate(s, "p1"), PaintScope.Whole, false, false, false), (f, p) => Red);
            int painted = s.Book.Count;
            var hold = new object();
            foreach (double size in new[] { 220.0, 250.0, 280.0 }) s.Resize("p1", new Dictionary<string, double> { { "size", size } }, hold);
            s.Undo();
            Assert.IsFalse(s.Part("p1").Options.ContainsKey("size"), "back to how it was before the button was pressed");
            Assert.AreEqual(painted, s.Surface.Faces.Count(f => s.Book.Own(f).HasValue));
            s.Redo();
            Assert.AreEqual(280.0, s.Part("p1").Options["size"]);
        }

        private static bool IsRed(DesignerSession s, SurfaceFace f) { return s.Book.Shown(f).Colour == Red.Colour; }

        [Test]
        public void PaintStaysWhereItWasWhenAPartGetsMorePlates()
        {
            DesignerSession s = BallAndBeam();
            s.Paint(s.Surface.Faces.Where(f => f.Part == "p1" && Surface.IsMain(f) && f.Centre.Y > 0).ToList(), (f, p) => Red);
            int before = s.Surface.Faces.Count(f => f.Part == "p1");
            s.Resize("p1", new Dictionary<string, double> { { "size", 900 }, { "plates", 8 } });
            List<SurfaceFace> plates = s.Surface.Faces.Where(f => f.Part == "p1" && f.Corners.Length == 6 && Surface.IsMain(f)).ToList();
            Assert.AreNotEqual(before, s.Surface.Faces.Count(f => f.Part == "p1"), "this test needs a step at which the plates change");
            Assert.IsTrue(plates.Where(f => f.Normal.Y > 0.3).All(f => IsRed(s, f)), "the upper half");
            Assert.IsFalse(plates.Where(f => f.Normal.Y < -0.3).Any(f => IsRed(s, f)), "the lower half");
        }

        [Test]
        public void UndoBringsBackThePaintOfEveryStep()
        {
            DesignerSession s = BallAndBeam();
            System.Action<double> size = metres => s.Resize("p1", new Dictionary<string, double> { { "size", metres } });
            s.Paint(new[] { Plate(s, "p1") }, (f, p) => Red);
            size(220);
            s.Paint(new[] { s.Surface.Faces.First(f => s.Book.Own(f).HasValue) }, (f, p) => new Paint(PaintStyle.Armor, 0x3f7fd0));
            size(200);
            for (int i = 0; i < 3; i++) s.Undo();
            Assert.AreEqual(200.0, PartsLibrary.Find("ball").Complete(s.Part("p1").Options)["size"]);
            Assert.AreEqual(1, s.Surface.Faces.Count(f => s.Book.Own(f).HasValue && IsRed(s, f)), "red again, not blue");
        }

        [Test]
        public void ADragIsOneStepAndStartsFromTheBeginning()
        {
            DesignerSession s = BallAndBeam();
            Vec3 start = DesignSteps.CentreOf(s.Bare, "p2");
            var hold = new object();
            foreach (double far in new[] { 5.0, 12.0, 20.0 }) s.Shift(d => DesignSteps.MoveBy(d, "p2", new Vec3(0, far, 0), AdjustAxes.Design), hold);
            Assert.AreEqual(20.0, (DesignSteps.CentreOf(s.Bare, "p2") - start).Length, 1e-6);
            s.Undo();
            Assert.AreEqual(0.0, (DesignSteps.CentreOf(s.Bare, "p2") - start).Length, 1e-9);
        }

        [Test]
        public void AMirroredPartIsPaintedToo()
        {
            DesignerSession s = BallAndBeam();
            s.Paint(new[] { Plate(s, "p2") }, (f, p) => Red);
            Assert.IsTrue(s.Mirror("p2"));
            Assert.AreEqual(1, s.Surface.Faces.Count(f => f.Part == "p3" && s.Book.Own(f).HasValue));
        }

        [Test]
        public void FillingPutsAPartOnEveryJointAlikeInOneStep()
        {
            var s = new DesignerSession(new Design("Test", DesignKind.Station));
            s.Add("hub", AsItComes, null);
            OpenSocket side = DesignSteps.OpenSockets(s.Bare).First(o => System.Math.Abs(o.Placement.Z.Y) < 0.1);
            Snap first = DesignSnap.Find(s.Bare, "deck", AsItComes, SnapAim.Near(side.Placement.At));
            s.AddAll("deck", new[] { first }.Concat(DesignSnap.Alike(s.Bare, "deck", first)));
            Assert.AreEqual(7, s.Bare.Parts.Count, "a hub has six sides");
            s.Undo();
            Assert.AreEqual(1, s.Bare.Parts.Count);
        }

        [Test]
        public void ADesignSurvivesAFileWithItsPaint()
        {
            DesignerSession s = BallAndBeam();
            s.Paint(s.Reach(Plate(s, "p1"), PaintScope.Whole, false, false, false), (f, p) => Red);
            Assert.Greater(s.Book.Count, 20);
            Design read;
            string problem;
            Assert.IsTrue(DesignFile.TryRead(DesignFile.Write(s.Design), out read, out problem), problem);
            Assert.AreEqual(s.Book.Count, new DesignerSession(read).Book.Count);
        }

        [Test]
        public void SavingIsOnlyNeededAfterAChange()
        {
            var s = new DesignerSession(BallAndBeam().Design);
            Assert.IsFalse(s.HasUnsavedChanges);
            s.Paint(new[] { Plate(s, "p1") }, (f, p) => Red);
            Assert.IsTrue(s.HasUnsavedChanges);
            s.MarkSaved();
            s.Remove("p2");
            Assert.IsTrue(s.HasUnsavedChanges);
        }
    }
}
