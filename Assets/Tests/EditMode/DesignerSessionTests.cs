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
