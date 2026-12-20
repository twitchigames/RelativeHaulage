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

        /// <summary>One thing the player did: a change of parts or decals (Before and After), a change of paint, or parts with the paint that went along.</summary>
        private sealed class Step
        {
            public Design Before, After;
            public PaintStep Paint;
            public bool HasParts { get { return After != null; } }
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
        /// <summary>Goes up every time the decals or what lies under them change.</summary>
        public int DecalVersion { get; private set; }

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
            Surface = null;   // so that everything is made again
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
            Change(DesignSteps.Change(_design, id, options), new Dictionary<string, string> { { id, id } }, hold);
        }

        /// <summary>
        /// Moves or turns parts with a change that always starts from how the design was before the hold began, so that a long drag
        /// does not gather small errors.
        /// </summary>
        public void Shift(Func<Design, Design> change, object hold) { Change(change(IsHeld(hold) ? _done[_done.Count - 1].Before : _design), NoCopies, hold); }

        private bool IsHeld(object hold) { return hold != null && _done.Count > 0 && ReferenceEquals(_done[_done.Count - 1].Hold, hold); }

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
        private void Change(Design after, IReadOnlyDictionary<string, string> copies, object hold = null)
        {
            if (ReferenceEquals(after, _design)) return;
            after = DecalSteps.CarryOver(_design, after);
            Surface before = Surface;
            var step = new Step { Before = _design, After = after, Hold = hold };
            var paint = new List<(SurfaceFace, Paint?, Paint?)>();
            if (IsHeld(hold))
            {
                Step sofar = _done[_done.Count - 1];
                step.Before = sofar.Before;
                if (sofar.Paint != null) paint.AddRange(sofar.Paint.Changes);
                _done.Remove(sofar);
            }
            Remember(step);
            Show(after);
            foreach (KeyValuePair<string, string> copy in copies) paint.AddRange(CopyPaint(FacesOf(before, copy.Key), FacesOf(Surface, copy.Value)));
            if (paint.Count > 0) step.Paint = new PaintStep(paint);
        }

        private static List<SurfaceFace> FacesOf(Surface surface, string part)
        {
            var faces = new List<SurfaceFace>();
            foreach (SurfaceFace face in surface.Faces) if (face.Part == part) faces.Add(face);
            return faces;
        }

        /// <summary>
        /// A part makes its faces in a fixed order, so the same face of the same kind of part has the same number, whatever its
        /// size. If the number of faces is another one, because a larger part has more plates or the player chose other tiles, every
        /// face gets the paint of what was in its place. Returns what changed, for undo.
        /// </summary>
        private IReadOnlyList<(SurfaceFace, Paint?, Paint?)> CopyPaint(List<SurfaceFace> from, List<SurfaceFace> to)
        {
            var source = new Dictionary<SurfaceFace, Paint?>();   // looked up first, because an old and a new face can have the same key
            if (from.Count == to.Count) for (int i = 0; i < to.Count; i++) source[to[i]] = Book.Own(from[i]);
            else if (Book.HasAny(from)) source = PaintTransfer.Between(from, to, Book);
            else foreach (SurfaceFace face in to) source[face] = null;
            PaintStep step = Book.Apply(to, (face, shown) => source[face]);
            return step != null ? step.Changes : new (SurfaceFace, Paint?, Paint?)[0];
        }

        private void Show(Design design)
        {
            bool hasOtherParts = Surface == null || !ReferenceEquals(design.Parts, _design.Parts);
            _design = design;
            DecalVersion++;
            if (!hasOtherParts) return;
            Parts = DesignSteps.Build(design, 0);
            Surface = DesignSurface.Of(Parts, Surface);
            _ground = new DecalGround(Parts, Surface, _ground);
            Version++;
        }

        // ---- Decals ----

        private DecalGround _ground;

        public IReadOnlyList<Decal> Decals { get { return _design.Decals; } }

        /// <summary>The decal with this id, or null.</summary>
        public Decal Decal(int id) { return DecalSteps.Find(_design, id); }

        /// <summary>All decals as they lie on the surface, from the lowest to the one on top.</summary>
        public List<DecalPatch> DecalPatches() { return _ground.Cut(_design.Decals); }

        /// <summary>How a decal would lie on the surface, without adding it.</summary>
        public DecalPatch TryOut(Decal decal) { return _ground.Cut(decal); }

        /// <summary>The topmost decal at a place on a face, or null.</summary>
        public Decal DecalAt(SurfaceFace face, Vec3 place)
        {
            List<DecalPatch> patches = DecalPatches();
            for (int i = patches.Count - 1; i >= 0; i--) if (patches[i].Holds(face, place)) return patches[i].Decal;
            return null;
        }

        /// <summary>The spot for a decal on exactly this place of a face. Its top points up, or to the front on a face that looks up or down.</summary>
        public DesignSpot DecalSpot(SurfaceFace face, Vec3 place) { return _ground.SpotOn(face, place, new Vec3(0, 0, 1)); }

        /// <summary>The decal on a place of a face that somebody at eye points to, or on a better face beside it. eyeUp is what they see as up. See DecalGround.Put.</summary>
        public Decal PutDecal(Decal decal, SurfaceFace face, Vec3 place, Vec3 eye, Vec3 eyeUp) { return _ground.Put(decal, face, place, eye, eyeUp); }

        /// <summary>The same decal on the other side, left or right, or null if it has no place there.</summary>
        public Decal Opposite(Decal decal) { return DecalSteps.Opposite(decal, Parts, Surface); }

        /// <summary>Adds a decal, and with bothSides also its mirror image. Returns its id, or 0 if the design has too many.</summary>
        public int AddDecal(Decal decal, bool bothSides)
        {
            Decal opposite = bothSides ? Opposite(decal) : null;
            Design after = opposite != null ? DecalSteps.Add(_design, decal, opposite) : DecalSteps.Add(_design, decal);
            if (ReferenceEquals(after, _design)) return 0;
            ChangeDecals(after);
            return _design.Decals[_design.Decals.Count - (opposite != null ? 2 : 1)].Id;
        }

        /// <summary>
        /// Changes a decal, and with bothSides also the one that is its mirror image. Steps in a row with the same hold count as one
        /// step for undo, so that the decal can follow a slider.
        /// </summary>
        public void ChangeDecal(int id, Func<Decal, Decal> change, bool bothSides, object hold = null)
        {
            Decal now = Decal(id), twin = bothSides ? DecalSteps.TwinOf(_design, now, Parts, Surface) : null;
            Decal changed = change(now), opposite = twin != null ? Opposite(changed) : null;
            Design after = DecalSteps.Replace(_design, changed);
            ChangeDecals(opposite != null ? DecalSteps.Replace(after, opposite.WithId(twin.Id)) : after, hold);
        }

        public void RemoveDecal(int id, bool bothSides)
        {
            Decal twin = bothSides ? DecalSteps.TwinOf(_design, Decal(id), Parts, Surface) : null;
            ChangeDecals(twin != null ? DecalSteps.Remove(_design, id, twin.Id) : DecalSteps.Remove(_design, id));
        }

        /// <summary>Puts the mirror image of a decal on the other side. Returns false if it has no place there or is there already.</summary>
        public bool MirrorDecal(int id)
        {
            Decal opposite = Opposite(Decal(id));
            if (opposite == null || DecalSteps.TwinOf(_design, Decal(id), Parts, Surface) != null) return false;
            Design after = DecalSteps.Add(_design, opposite);
            if (ReferenceEquals(after, _design)) return false;
            ChangeDecals(after);
            return true;
        }

        private void ChangeDecals(Design after, object hold = null)
        {
            Step last = _done.Count > 0 ? _done[_done.Count - 1] : null;
            if (hold != null && last != null && ReferenceEquals(last.Hold, hold)) last.After = after;
            else Remember(new Step { Before = _design, After = after, Hold = hold });
            Show(after);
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
            for (int i = start; i < _done.Count; i++) if (!_done[i].HasParts) changes.AddRange(_done[i].Paint.Changes);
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
            if (step.HasParts) Show((back ? step.Before : step.After).WithName(_design.Name));
            if (step.Paint == null) return new HashSet<string>();
            if (back) Book.Undo(step.Paint); else Book.Redo(step.Paint);
            _paintChanged = true;
            return step.HasParts ? new HashSet<string>() : PartsOf(step.Paint);   // parts with another shape are made again anyway
        }
    }
}
