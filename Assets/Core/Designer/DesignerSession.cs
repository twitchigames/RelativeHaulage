using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>How much one click paints.</summary>
    public enum PaintScope { OneFace, Whole, Alike }

    /// <summary>
    /// One design while a player works on it: its parts, its paint, and every step back. The screen asks here what to draw and
    /// passes on what the player does. No Unity code, so it can be tested.
    /// </summary>
    public sealed class DesignerSession
    {
        private const int MostSteps = 200;

        /// <summary>One thing the player did. Exactly one of the two kinds is set: a change of parts or a change of paint.</summary>
        private sealed class Step
        {
            public Design Before, After;
            public PaintStep Paint;
            /// <summary>Steps with the same object here belong to one press of a button, and are taken back as one.</summary>
            public object Hold;
        }

        private readonly List<Step> _done = new List<Step>();
        private readonly List<Step> _undone = new List<Step>();
        private Design _design;
        private Design _saved;
        private bool _paintChanged;
        private int _strokeStart = -1;

        public PaintBook Book { get; private set; }
        public Surface Surface { get; private set; }
        public IReadOnlyList<PlacedPart> Parts { get; private set; }

        /// <summary>Goes up every time the parts change, so the screen knows when to build everything again.</summary>
        public int Version { get; private set; }

        public DesignerSession(Design design) { Open(design); }

        /// <summary>The design with its paint, as it can be saved.</summary>
        public Design Design { get { return _design.WithPaint(Book.Save(Surface)); } }

        public DesignKind Kind { get { return _design.Kind; } }
        public string Name { get { return _design.Name; } }
        public double UsualSize { get { return DesignSurface.UsualSize(_design.Kind); } }
        public bool CanUndo { get { return _done.Count > 0; } }
        public bool CanRedo { get { return _undone.Count > 0; } }
        public bool HasUnsavedChanges { get { return _paintChanged || !ReferenceEquals(_design, _saved); } }

        public void Open(Design design)
        {
            _done.Clear();
            _undone.Clear();
            Book = PaintBook.Load(design.Paint);
            Show(design);
            MarkSaved();
        }

        public void MarkSaved() { _saved = _design; _paintChanged = false; }

        public void Rename(string name) { if (name != _design.Name) _design = _design.WithName(name); }

        // ---- Parts ----

        public DesignPart Part(string id) { return id != null ? _design.Part(id) : null; }

        /// <summary>The design without its paint, for questions about snapping. It is the same object until the parts change.</summary>
        public Design Bare { get { return _design; } }

        public void Add(string type, IReadOnlyDictionary<string, double> options, DesignJoint at) { Change(DesignSteps.Add(_design, type, options, at)); }
        public void Remove(string id) { Change(DesignSteps.Remove(_design, id)); }
        /// <summary>Gives a part other sizes. Steps in a row with the same hold count as one step for undo.</summary>
        public void Resize(string id, IReadOnlyDictionary<string, double> options, object hold = null)
        {
            Step last = _done.Count > 0 ? _done[_done.Count - 1] : null;
            bool goesOn = hold != null && last != null && ReferenceEquals(last.Hold, hold);
            Change(DesignSteps.Change(_design, id, options), new Dictionary<string, string> { { id, id } });
            Step made = _done[_done.Count - 1];
            made.Hold = hold;
            if (!goesOn || made == last) return;
            made.Before = last.Before;
            _done.Remove(last);
        }
        /// <summary>Copies a part, with all that hangs on it and its paint, to the other side. Returns false if there is no free joint there.</summary>
        public bool Mirror(string id)
        {
            IReadOnlyDictionary<string, string> copies;
            Design mirrored = DesignSnap.Mirror(_design, id, out copies);
            if (ReferenceEquals(mirrored, _design)) return false;
            Change(mirrored, copies);
            return true;
        }

        /// <summary>Adds the same part in several places, as one step.</summary>
        public void AddAll(string type, IEnumerable<Snap> places)
        {
            Design design = _design;
            foreach (Snap place in places) design = DesignSteps.Add(design, type, place.Options, place.Joint);
            Change(design, NoCopies);
        }

        public void Turn(string id, int steps) { Change(DesignSteps.Turn(_design, id, steps)); }

        private static readonly IReadOnlyDictionary<string, string> NoCopies = new Dictionary<string, string>();

        private void Change(Design after) { Change(after, NoCopies); }

        /// <summary>Takes over a design that was made from this one. copies tells which part gets its paint from which: the key gives, the value gets.</summary>
        private void Change(Design after, IReadOnlyDictionary<string, string> copies)
        {
            if (ReferenceEquals(after, _design)) return;
            Surface before = Surface;
            Remember(new Step { Before = _design, After = after });
            Show(after);
            foreach (KeyValuePair<string, string> copy in copies) CopyPaint(FacesOf(before, copy.Key), FacesOf(Surface, copy.Value));
        }

        private static List<SurfaceFace> FacesOf(Surface surface, string part)
        {
            var faces = new List<SurfaceFace>();
            foreach (SurfaceFace face in surface.Faces) if (face.Part == part) faces.Add(face);
            return faces;
        }

        /// <summary>
        /// A part makes its faces in a fixed order, so the same face of the same kind of part has the same number, whatever its
        /// size. If the number of faces is another one, because of other plates or a joint that was covered, the paint cannot be
        /// matched that way and the paint of the same places is kept. The old paint stays in the book, so undo needs nothing more.
        /// </summary>
        private void CopyPaint(List<SurfaceFace> from, List<SurfaceFace> to)
        {
            if (from.Count != to.Count) return;
            for (int i = 0; i < from.Count; i++) Book.Copy(from[i], to[i]);
        }

        private void Show(Design design)
        {
            _design = design;
            Parts = DesignSteps.Build(design, 0);
            Surface = DesignSurface.Of(Parts);
            Version++;
        }

        // ---- Paint ----

        /// <summary>The faces that a click on a face paints.</summary>
        public List<SurfaceFace> Reach(SurfaceFace face, PaintScope scope, bool mirrorX, bool mirrorY, bool mirrorZ)
        {
            List<SurfaceFace> picked = scope == PaintScope.Whole ? Surface.Whole(face) : scope == PaintScope.Alike ? Surface.Alike(face) : new List<SurfaceFace> { face };
            if (!mirrorX && !mirrorY && !mirrorZ) return picked;
            var all = new HashSet<SurfaceFace>();
            foreach (SurfaceFace one in picked) all.UnionWith(Surface.Mirrored(one, mirrorX, mirrorY, mirrorZ));
            return new List<SurfaceFace>(all);
        }

        /// <summary>Paints faces and returns the parts that look different now. See PaintBook.Apply for change.</summary>
        public HashSet<string> Paint(IEnumerable<SurfaceFace> faces, Func<SurfaceFace, Paint, Paint?> change)
        {
            PaintStep step = Book.Apply(faces, change);
            if (step == null) return new HashSet<string>();
            _paintChanged = true;
            Remember(new Step { Paint = step });
            return PartsOf(step);
        }

        /// <summary>Until EndStroke, all painting counts as one step, so that a long stroke is undone in one go.</summary>
        public void BeginStroke() { _strokeStart = _done.Count; }

        public void EndStroke()
        {
            int start = _strokeStart;
            _strokeStart = -1;
            if (start < 0 || _done.Count - start < 2) return;
            var changes = new List<(SurfaceFace, Paint?, Paint?)>();
            for (int i = start; i < _done.Count; i++) if (_done[i].Paint != null) changes.AddRange(_done[i].Paint.Changes);
            _done.RemoveRange(start, _done.Count - start);
            _done.Add(new Step { Paint = new PaintStep(changes) });
        }

        private static HashSet<string> PartsOf(PaintStep step)
        {
            // Joints are only made between faces of one part, so paint never changes the look of another part.
            var parts = new HashSet<string>();
            foreach ((SurfaceFace face, Paint? before, Paint? after) in step.Changes) parts.Add(face.Part);
            return parts;
        }

        // ---- Steps back ----

        private void Remember(Step step)
        {
            _undone.Clear();
            _done.Add(step);
            if (_done.Count > MostSteps && _strokeStart < 0) _done.RemoveAt(0);
        }

        /// <summary>Takes the last step back. Returns the parts whose paint changed. After a change of parts, Version has gone up instead.</summary>
        public HashSet<string> Undo() { return Move(_done, _undone, true); }
        public HashSet<string> Redo() { return Move(_undone, _done, false); }

        private HashSet<string> Move(List<Step> from, List<Step> to, bool back)
        {
            if (from.Count == 0) return new HashSet<string>();
            Step step = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(step);
            if (step.Paint == null)
            {
                Show((back ? step.Before : step.After).WithName(_design.Name));
                return new HashSet<string>();
            }
            if (back) Book.Undo(step.Paint); else Book.Redo(step.Paint);
            _paintChanged = true;
            return PartsOf(step.Paint);
        }
    }
}
